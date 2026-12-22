using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Notificaciones;

/// <summary>
/// HU-62 de punta a punta: el evento de otra área entra por la bandeja, se procesa en segundo plano, se crea la
/// notificación una sola vez, se envía por correo y el destinatario la ve (y solo él) en su centro de notificaciones.
/// </summary>
public sealed class NotificacionesDeHitosTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public NotificacionesDeHitosTests(ApiDePrueba api) => _api = api;

    [Theory]
    [InlineData(0, true)]
    [InlineData(14, false)]
    public async Task Suspension_deduplica_por_hecho_tipo_y_cuenta(int cantidad, bool indefinida)
    {
        // La misma cuenta puede ser becaria y financiera. Ambos tipos deben quedar disponibles.
        var cuenta = ApiDePrueba.AdministradorFinanciero;
        var suspensionId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var pagos = Enumerable.Range(0, cantidad).Select(_ => new { calendarioId = Guid.NewGuid(),
            desembolsoId = Guid.NewGuid(), fechaProgramada = "2027-02-01", monto = 100, moneda = "USD" }).ToList();
        var individual = Sobre("BecaSuspendida", new { suspensionId, becaId, becarioId = cuenta,
            motivo = "Documentación pendiente", accionEsperada = "Enviar informe", revisionIndefinida = indefinida,
            fechaDeRevision = indefinida ? null : "2027-03-14" });
        var financiero = Sobre("DesembolsosDetenidosPorSuspension", new { suspensionId, becaId, desembolsos = pagos });
        foreach (var sobre in new[] { individual, financiero })
        {
            await Publicar(sobre);
            await Publicar(sobre);
            await Publicar(sobre with { eventoId = Guid.NewGuid() });
        }
        await ProcesarBandeja();
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var avisos = await db.Notificaciones.AsNoTracking().Where(n => n.EventoOrigen.Id == suspensionId).ToListAsync();
        var personal = avisos.Should().ContainSingle(n => n.Tipo == individual.tipo).Subject;
        personal.Destinatario.CuentaId.Valor.Should().Be(cuenta);
        personal.Contenido.QueOcurrio.Should().Contain("Documentación pendiente").And
            .Contain(indefinida ? "indefinida" : "14/03/2027");
        personal.Contenido.Accion.Descripcion.Should().Be("Enviar informe");
        var porFinanzas = avisos.Where(n => n.Tipo == financiero.tipo).ToList();
        if (cantidad == 0)
            porFinanzas.Should().BeEmpty();
        else
        {
            porFinanzas.Select(n => n.Destinatario.CuentaId.Valor).Should().BeEquivalentTo(
                new[] { cuenta, ApiDePrueba.SegundoFinanciero });
            foreach (var aviso in porFinanzas)
                foreach (var pago in pagos)
                    aviso.Contenido.QueOcurrio.Should().Contain(pago.desembolsoId.ToString());
        }
    }

    [Theory]
    [InlineData("PostulacionRecibida", "POS-PRUEBA", false)]
    [InlineData("PostulacionEnVerificacion", "verificación documental", false)]
    [InlineData("CicloDePostulacionCerrado", "3 postulaciones en verificación", true)]
    [InlineData("DocumentoRechazado", "Constancia ilegible", false)]
    [InlineData("DocumentoReemplazado", "Constancia", true)]
    [InlineData("DocumentoCargado", "Constancia", true)]
    [InlineData("PostulacionEnEvaluacion", "pasó a evaluación", false)]
    [InlineData("PostulacionNoElegible", "Constancia ilegible", false)]
    [InlineData("CompletitudDelCicloResuelta", "3 postulaciones", true)]
    [InlineData("ResultadoNoElegibleAnulado", "reabrió el plazo", false)]
    [InlineData("PostulacionRetirada", "fue retirada", false)]
    public async Task RecibeElSobreDePostulacionesYEntregaElAvisoUnaSolaVez(string nombre, string mensaje, bool alCoordinador)
    {
        var eventoId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var sobre = new
        {
            eventoId, nombre, version = 1, origen = "Ascenso.Postulaciones", ocurridoEn = DateTimeOffset.UtcNow,
            personaId = alCoordinador ? Guid.NewGuid() : ApiDePrueba.PostulanteConCorreo, programaId = Guid.NewGuid(),
            datos = new
            {
                postulacionId, documentoId = Guid.NewGuid(), numero = "POS-PRUEBA", proximoPaso = "Verificación documental",
                nombreDocumento = "Constancia", tipo = "Constancia", motivo = "Constancia ilegible", totalEnVerificacion = 3,
                fechaLimiteSubsanacion = DateTimeOffset.UtcNow.AddDays(2), totalEnEvaluacion = 3, totalNoElegible = 1,
                documentosSinRevisar = Array.Empty<object>(), destino = "Reabrir", documentos = new[] { "Constancia" },
                coordinadorId = alCoordinador ? (Guid?)ApiDePrueba.PostulanteConCorreo : null
            }
        };
        using var emisor = _api.ClienteDeServicio();
        (await emisor.PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await emisor.PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await ProcesarBandeja();
        await ProcesarBandeja();
        await EnviarPendientes();

        var id = await IdDeLaNotificacionDe(eventoId);
        _api.Correo.Enviadas.Should().Contain(id);
        using var titular = _api.ClienteDe(alCoordinador ? "Coordinador" : "Postulante", sujeto: ApiDePrueba.PostulanteConCorreo);
        var pagina = await titular.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones);
        var aviso = pagina!.Notificaciones.Should().ContainSingle(n => n.Id == id).Subject;
        aviso.QueOcurrio.Should().Contain(mensaje);
        aviso.Enlace.Should().Be(alCoordinador ? "/postulacion/verificacion" : $"/postulacion/{postulacionId}");
    }

    [Fact]
    public async Task FinDeBecaGeneraAvisosLegalesResumenYConciliacionSinDuplicados()
    {
        var becaId = Guid.NewGuid();
        var pagos = Enumerable.Range(0, 2).Select(_ => new { desembolsoId = Guid.NewGuid(),
            periodo = "2026-1", monto = 300, moneda = "USD" }).ToList();
        var legal = Sobre("BecaRevocada", new { becaId, becarioId = Guid.NewGuid(), motivo = "Motivo", causa = "Otra" });
        var resumen = Sobre("DesembolsosCanceladosPorFinDeBeca", new { eventoDeFinDeBecaId = legal.eventoId,
            becaId, causa = "Revocacion", desembolsos = pagos });
        var pago = Guid.NewGuid();
        var alerta = Sobre("PagoPosteriorAlCambioDeEstado", new { becaId, desembolsoId = pago, monto = 100,
            moneda = "USD", estadoDeLaBeca = "Revocada", instanteDelCambio = DateTimeOffset.UtcNow.AddSeconds(-2),
            confirmadoEn = DateTimeOffset.UtcNow });
        foreach (var sobre in new[] { resumen, legal, alerta })
        {
            await Publicar(sobre);
            await Publicar(sobre);
        }
        await ProcesarBandeja();
        await using var scope = _api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var avisos = await db.Notificaciones.AsNoTracking()
            .Where(n => n.EventoOrigen.Id == legal.eventoId || n.EventoOrigen.Id == pago).ToListAsync();
        Assert.Equal(4, avisos.Count(n => n.Tipo == legal.tipo));
        Assert.Equal(2, avisos.Count(n => n.Tipo == alerta.tipo));
        Assert.Equal(2, avisos.Count(n => n.Tipo == resumen.tipo));
        foreach (var aviso in avisos.Where(n => n.Tipo == resumen.tipo))
            foreach (var d in pagos) Assert.Contains(d.desembolsoId.ToString(), aviso.Contenido.QueOcurrio);
    }

    [Fact]
    public async Task ReactivacionAgrupaPagosYNotificaUnaVezPorCuenta()
    {
        var cuenta = ApiDePrueba.AdministradorFinanciero;
        var suspensionId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var pagos = Enumerable.Range(0, 2).Select(_ => new { calendarioId = Guid.NewGuid(),
            desembolsoId = Guid.NewGuid(), fechaProgramada = "2027-02-01", monto = 100, moneda = "USD" }).ToList();
        var personal = Sobre("BecaReactivada", new { suspensionId, becaId, becarioId = cuenta, periodoVigente = "2027-1" });
        var resumen = Sobre("DesembolsosReanudadosPorReactivacion", new { reactivacionId = personal.eventoId,
            becaId, desembolsos = pagos });
        foreach (var sobre in new[] { personal, resumen })
        {
            await Publicar(sobre);
            await Publicar(sobre);
        }
        await ProcesarBandeja();
        await using var scope = _api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var avisos = await db.Notificaciones.AsNoTracking().Where(n => n.EventoOrigen.Id == personal.eventoId).ToListAsync();
        avisos.Should().ContainSingle(n => n.Tipo == personal.tipo);
        var financieros = avisos.Where(n => n.Tipo == resumen.tipo).ToList();
        financieros.Should().HaveCount(2);
        foreach (var aviso in financieros)
            foreach (var pago in pagos) aviso.Contenido.QueOcurrio.Should().Contain(pago.desembolsoId.ToString());
    }

    [Fact]
    public async Task UnEventoRepetidoGeneraUnaSolaNotificacionQueSeEnviaYElDestinatarioLaVeYLaMarcaLeida()
    {
        var postulante = Guid.NewGuid();
        var sobre = Sobre("PostulacionRechazada", new { postulanteId = postulante, motivo = "documentación incompleta" });

        await Publicar(sobre);
        await Publicar(sobre); // la bandeja lo descarta
        await ProcesarBandeja();
        await ProcesarBandeja(); // reprocesar no duplica

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var notificaciones = await db.Notificaciones.AsNoTracking().ToListAsync();
            notificaciones.Where(n => n.EventoOrigen.Id == sobre.eventoId).Should().ContainSingle()
                .Which.Destinatario.CuentaId.Valor.Should().Be(postulante);
        }

        var cliente = _api.ClienteDe("Postulante", sujeto: postulante);
        var pagina = await cliente.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones);
        var notificacion = pagina!.Notificaciones.Should().ContainSingle().Subject;
        notificacion.Titulo.Should().Be("Resultado de su postulación");
        notificacion.QueOcurrio.Should().Contain("documentación incompleta");
        notificacion.Enlace.Should().Be("/postulaciones");
        pagina.NoLeidas.Should().Be(1);

        (await cliente.PostAsync($"api/comunicaciones/notificaciones/{notificacion.Id}/leida", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        pagina = await cliente.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones);
        pagina!.NoLeidas.Should().Be(0);
        pagina.Notificaciones[0].LeidaEn.Should().NotBeNull();
    }

    [Fact]
    public async Task ElCorreoSeEnviaAlDestinatarioConCorreoYUnaFallaDelProveedorQuedaRegistrada()
    {
        var enviado = Sobre("PostulacionRechazada", new { postulanteId = ApiDePrueba.PostulanteConCorreo });
        await Publicar(enviado);
        await ProcesarBandeja();
        await EnviarPendientes();

        var idEnviada = await IdDeLaNotificacionDe(enviado.eventoId);
        _api.Correo.Enviadas.Should().Contain(idEnviada);

        var fallido = Sobre("OfertaExpirada", new { postulanteId = ApiDePrueba.PostulanteConCorreo, programaId = Guid.NewGuid() });
        _api.Correo.Fallar = true;
        try
        {
            await Publicar(fallido);
            await ProcesarBandeja();
            await EnviarPendientes();
        }
        finally
        {
            _api.Correo.Fallar = false;
        }

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var notificaciones = await db.Notificaciones.AsNoTracking().ToListAsync();
        var fallida = notificaciones.Where(n => n.EventoOrigen.Id == fallido.eventoId)
            .Should().ContainSingle(n => n.Destinatario.CuentaId.Valor == ApiDePrueba.PostulanteConCorreo).Subject;
        fallida.Entregas.Should().ContainSingle(e => e.Canal == Canal.Correo)
            .Which.Estado.Should().Be(EstadoDeEntrega.Fallida);
        (await db.Bitacora.AsNoTracking().Where(b => b.Evento.Contains(nameof(NotificacionFallida))).ToListAsync())
            .Should().Contain(b => b.Datos.Contains(fallida.Id.Valor.ToString()));
    }

    [Fact]
    public async Task SinTokenEsNoAutorizadoYUnaNotificacionAjenaNoExiste()
    {
        (await _api.CreateClient().GetAsync("api/comunicaciones/notificaciones"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var duena = Guid.NewGuid();
        var sobre = Sobre("PostulacionRechazada", new { postulanteId = duena });
        await Publicar(sobre);
        await ProcesarBandeja();
        var id = await IdDeLaNotificacionDe(sobre.eventoId);

        var otro = _api.ClienteDe("Postulante");
        (await otro.PostAsync($"api/comunicaciones/notificaciones/{id}/leida", null))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otro.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones))!
            .Notificaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task UnEventoIlegibleSeDescartaSinReintentosYUnoDesconocidoSeIgnora()
    {
        var ilegible = Sobre("PostulacionRechazada", new { otroCampo = 1 });
        var desconocido = Sobre("EventoQueNoNotifica", new { valor = 1 });
        await Publicar(ilegible);
        await Publicar(desconocido);
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var recibidos = await db.EventosRecibidos.AsNoTracking()
            .Where(e => e.EventoId == ilegible.eventoId || e.EventoId == desconocido.eventoId).ToListAsync();
        recibidos.Should().HaveCount(2).And.OnlyContain(e => e.ProcesadoEn != null);
        (await db.Notificaciones.AsNoTracking().ToListAsync())
            .Should().NotContain(n => n.EventoOrigen.Id == ilegible.eventoId || n.EventoOrigen.Id == desconocido.eventoId);
    }

    [Fact]
    public async Task Un_fallo_al_guardar_los_avisos_financieros_deja_el_sobre_reintentable()
    {
        var suspensionId = Guid.NewGuid();
        var resumen = Sobre("DesembolsosDetenidosPorSuspension", new { suspensionId, becaId = Guid.NewGuid(),
            desembolsos = new[] { new { desembolsoId = Guid.NewGuid(), calendarioId = Guid.NewGuid(),
                fechaProgramada = "2027-03-01", monto = 100, moneda = "USD" } } });
        await Publicar(resumen);
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE comunicaciones.notificacion ADD CONSTRAINT fallo_aviso_c2 CHECK (tipo <> 'DesembolsosDetenidosPorSuspension') NOT VALID");
        try
        {
            Func<Task> procesar = ProcesarBandeja;
            await procesar.Should().ThrowAsync<DbUpdateException>();
            (await db.Notificaciones.CountAsync(n => n.EventoOrigen.Id == suspensionId)).Should().Be(0);
            (await db.EventosRecibidos.SingleAsync(e => e.EventoId == resumen.eventoId)).ProcesadoEn.Should().BeNull();
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE comunicaciones.notificacion DROP CONSTRAINT fallo_aviso_c2");
        }
        await ProcesarBandeja();
        (await db.Notificaciones.CountAsync(n => n.EventoOrigen.Id == suspensionId)).Should().Be(2);
    }

    [Fact]
    public async Task C6_IntegridadDeBitacoraYPermisosDeUsuarioGeneranNotificaciones()
    {
        var secuencia = (long)int.MaxValue + 42L;
        var registroAfectado = Guid.NewGuid();
        var integridad = Sobre("IntegridadDeBitacoraComprometida", new
        {
            registroAfectadoId = registroAfectado, secuencia, motivo = "El sello no coincide",
            detectadaEn = DateTimeOffset.UtcNow, registroDeAlertaId = Guid.NewGuid(),
            destinatarios = new[] { "Direccion" }
        });
        var usuarioTodos = Guid.NewGuid();
        var permisosTodos = Sobre("PermisosDeUsuarioCambiados", new
        {
            usuarioId = usuarioTodos, tipoAnterior = "Coordinador", tipoNuevo = "Direccion",
            alcanceAnterior = "Programas", programasAnteriores = new[] { Guid.NewGuid() },
            alcanceNuevo = "Todos", programasNuevos = Array.Empty<Guid>(), ocurridoEn = DateTimeOffset.UtcNow
        });
        var usuarioProgramas = Guid.NewGuid();
        var permisosProgramas = Sobre("PermisosDeUsuarioCambiados", new
        {
            usuarioId = usuarioProgramas, tipoAnterior = "EvaluadorExterno", tipoNuevo = "Coordinador",
            alcanceAnterior = "ComitesDe", programasAnteriores = Array.Empty<Guid>(),
            alcanceNuevo = "Programas", programasNuevos = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() },
            ocurridoEn = DateTimeOffset.UtcNow
        });

        foreach (var sobre in new[] { integridad, permisosTodos, permisosProgramas })
            await Publicar(sobre);
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var avisosIntegridad = await db.Notificaciones.AsNoTracking()
            .Where(n => n.EventoOrigen.Id == integridad.eventoId).ToListAsync();
        var avisoIntegridad = avisosIntegridad.Should().ContainSingle().Subject;
        avisoIntegridad.Destinatario.CuentaId.Valor.Should().Be(ApiDePrueba.UsuarioDeDireccion);
        avisoIntegridad.Contenido.QueOcurrio.Should().Contain(secuencia.ToString())
            .And.Contain(registroAfectado.ToString()).And.Contain("El sello no coincide");
        avisoIntegridad.Contenido.Enlace.Should().Be("/auditoria/bitacora");

        var avisoTodos = (await db.Notificaciones.AsNoTracking()
                .Where(n => n.EventoOrigen.Id == permisosTodos.eventoId).ToListAsync())
            .Should().ContainSingle().Subject;
        avisoTodos.Destinatario.CuentaId.Valor.Should().Be(usuarioTodos);
        avisoTodos.Contenido.QueOcurrio.Should().Contain("Direccion").And.Contain("todos los programas")
            .And.Contain("siguiente operación");
        avisoTodos.Contenido.Enlace.Should().Be("/");

        var avisoProgramas = (await db.Notificaciones.AsNoTracking()
                .Where(n => n.EventoOrigen.Id == permisosProgramas.eventoId).ToListAsync())
            .Should().ContainSingle().Subject;
        avisoProgramas.Destinatario.CuentaId.Valor.Should().Be(usuarioProgramas);
        avisoProgramas.Contenido.QueOcurrio.Should().Contain("Coordinador").And.Contain("3 programas");
    }

    [Fact]
    public async Task C6_UsuarioDesactivadoNotificaAlUsuarioYAnulaSuPlazoDelComite()
    {
        var evaluador = Guid.NewGuid();
        await Publicar(Sobre("EvaluadorAsignado", new
        {
            evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = ApiDePrueba.ProgramaConCoordinador },
            cicloId = new { valor = Guid.NewGuid() }, postulacionId = new { valor = Guid.NewGuid() },
            evaluadorId = new { valor = evaluador }, fechaLimite = DateTimeOffset.UtcNow.AddDays(5)
        }));
        await ProcesarBandeja();

        var desactivacion = Sobre("UsuarioDesactivado", new
        {
            usuarioId = evaluador, tipo = "EvaluadorExterno", clase = "Evaluador",
            motivo = "Fin de contrato", ocurridoEn = DateTimeOffset.UtcNow
        });
        await Publicar(desactivacion);
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var plazo = await db.Plazos.AsNoTracking().SingleAsync(
            p => p.ResponsableId == evaluador && p.Tipo == TipoDePlazo.RevisionDelComite);
        plazo.Estado.Should().Be(EstadoDePlazo.Anulado);

        var avisos = await db.Notificaciones.AsNoTracking()
            .Where(n => n.EventoOrigen.Id == desactivacion.eventoId).ToListAsync();
        var aviso = avisos.Where(n => n.Destinatario.CuentaId.Valor == evaluador).Should().ContainSingle().Subject;
        aviso.Tipo.Should().Be("UsuarioDesactivado");
        aviso.Contenido.QueOcurrio.Should().Contain("EvaluadorExterno").And.Contain("Fin de contrato");
        aviso.Contenido.Accion.Descripcion.Should().Be("Ninguna");
        aviso.Contenido.Enlace.Should().Be("/");
    }

    [Fact]
    public async Task C6_DatosDePagoReporteFinancieroYDesembolsoReprogramadoNotificanSinDatosSensibles()
    {
        var becarioPropio = Guid.NewGuid();
        var datosPropios = Sobre("DatosDePagoRegistrados", new
        {
            becarioId = becarioPropio, ultimosCuatro = "1234", titularTerceroConfirmado = false,
            ocurridoEn = DateTimeOffset.UtcNow
        });
        var becarioTercero = Guid.NewGuid();
        var datosTercero = Sobre("DatosDePagoRegistrados", new
        {
            becarioId = becarioTercero, ultimosCuatro = "5678", titularTerceroConfirmado = true,
            ocurridoEn = DateTimeOffset.UtcNow
        });
        var usuarioReporte = Guid.NewGuid();
        var reporteId = Guid.NewGuid();
        var reporte = Sobre("ReporteFinancieroListo", new
        {
            reporteId, usuarioId = usuarioReporte, formato = "pdf", fechaDeCorte = "2026-12-15",
            estado = "Listo", archivoDisponible = true,
            urlFirmada = "https://almacenamiento.prueba/privado?token=secreto"
        });
        var becarioReprogramado = Guid.NewGuid();
        var reprogramado = Sobre("DesembolsoReprogramado", new
        {
            becaId = Guid.NewGuid(), becarioId = becarioReprogramado, desembolsoId = Guid.NewGuid(),
            desembolsoOrigenId = Guid.NewGuid(), monto = 1250.5m, moneda = "USD",
            fechaProgramada = "2027-02-15", estado = "Programado", destinatarioTipo = "Becario",
            destinatarioId = becarioReprogramado, ocurridoEn = DateTimeOffset.UtcNow
        });

        foreach (var sobre in new[] { datosPropios, datosTercero, reporte, reprogramado })
            await Publicar(sobre);
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();

        var avisoPropio = (await db.Notificaciones.AsNoTracking()
                .Where(n => n.EventoOrigen.Id == datosPropios.eventoId).ToListAsync())
            .Should().ContainSingle().Subject;
        avisoPropio.Destinatario.CuentaId.Valor.Should().Be(becarioPropio);
        avisoPropio.Contenido.QueOcurrio.Should().Contain("1234").And.NotContain("tercero");
        avisoPropio.Contenido.Enlace.Should().Be("/becas/datos-de-pago");

        var avisosTercero = await db.Notificaciones.AsNoTracking()
            .Where(n => n.EventoOrigen.Id == datosTercero.eventoId).ToListAsync();
        avisosTercero.Should().HaveCount(3);
        var delBecario = avisosTercero.Should().ContainSingle(n => n.Destinatario.CuentaId.Valor == becarioTercero).Subject;
        delBecario.Contenido.QueOcurrio.Should().Contain("5678").And.Contain("tercero");
        var financieros = avisosTercero.Where(n => n.Destinatario.CuentaId.Valor != becarioTercero).ToList();
        financieros.Select(n => n.Destinatario.CuentaId.Valor).Should().BeEquivalentTo(
            new[] { ApiDePrueba.AdministradorFinanciero, ApiDePrueba.SegundoFinanciero });
        financieros.Should().OnlyContain(n => n.Contenido.QueOcurrio.Contains("5678")
                                               && n.Contenido.Enlace == "/desembolsos"
                                               && n.Contenido.Accion.Descripcion == "Ninguna");

        var avisoReporte = (await db.Notificaciones.AsNoTracking()
                .Where(n => n.EventoOrigen.Id == reporte.eventoId).ToListAsync())
            .Should().ContainSingle().Subject;
        avisoReporte.Destinatario.CuentaId.Valor.Should().Be(usuarioReporte);
        avisoReporte.Contenido.QueOcurrio.Should().Contain("PDF").And.Contain("15/12/2026")
            .And.NotContain("secreto").And.NotContain("https://");
        avisoReporte.Contenido.Accion.Descripcion.Should().Be("Descargue el reporte financiero");
        avisoReporte.Contenido.Enlace.Should().Be($"/desembolsos/reportes/{reporteId}");

        var avisoReprogramado = (await db.Notificaciones.AsNoTracking()
                .Where(n => n.EventoOrigen.Id == reprogramado.eventoId).ToListAsync())
            .Should().ContainSingle().Subject;
        avisoReprogramado.Destinatario.CuentaId.Valor.Should().Be(becarioReprogramado);
        avisoReprogramado.Contenido.QueOcurrio.Should().Contain("USD").And.Contain("15/02/2027")
            .And.Contain("reprogramado");
        avisoReprogramado.Contenido.Accion.Descripcion.Should().Be("Ninguna");
        avisoReprogramado.Contenido.Enlace.Should().Be("/becas/desembolsos");
    }

    [Fact]
    public async Task Area5_OnceEventosDelOutbox_GeneranAvisosSinDatosSensibles()
    {
        var eventos = new List<(SobreDePrueba Sobre, int AvisosEsperados)>
        {
            (Sobre("ConsecuenciaDescartada", new
            {
                becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), programaId = Guid.NewGuid(), periodo = "2026-2",
                original = "LlamadoDeAtencion", elegida = "Suspension", avisarBecario = true,
                condicionesIncumplidas = new[] { new { nombre = "Promedio", obtenido = 12.5m } }
            }), 1),
            (Sobre("RenovacionRechazada", new
            {
                renovacionId = Guid.NewGuid(), becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(), periodo = "2027-1", periodoAcademicoId = Guid.NewGuid(),
                motivo = "Documentación incompleta", avisarBecario = true, instante = DateTimeOffset.UtcNow
            }), 1),
            (Sobre("RenovacionNoSolicitada", new
            {
                becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(),
                programaId = ApiDePrueba.ProgramaConCoordinador,
                periodo = "2027-1", periodoAcademicoId = Guid.NewGuid(), instante = DateTimeOffset.UtcNow
            }), 2),
            (Sobre("SolicitudTardiaAutorizada", new
            {
                becaId = Guid.NewGuid(), plazo = DateTimeOffset.UtcNow.AddDays(5),
                justificacion = "Justificación interna", instante = DateTimeOffset.UtcNow
            }), 1),
            (Sobre("AvisoDeConclusion", new
            {
                aviso = "Gracia", becaId = Guid.NewGuid(), programaId = Guid.NewGuid(), periodoAcademicoId = Guid.NewGuid(),
                coordinadorId = Guid.NewGuid(), rol = "AdministradorFinanciero", excepcionAConclusionAutomatica = false,
                dia = "2027-01-15", vence = DateTimeOffset.UtcNow.AddDays(5), instante = DateTimeOffset.UtcNow
            }), 2),
            (Sobre("BecaConcluida", new
            {
                becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(), programaId = Guid.NewGuid(),
                periodo = "2026-2", periodoAcademicoId = Guid.NewGuid(), causa = "DuracionCumplida",
                motivo = "Justificación interna", versionDeEstado = 9L, versionFinancieraAnterior = 6L,
                instante = DateTimeOffset.UtcNow
            }), 4),
            (Sobre("PausaSolicitada", new
            {
                solicitudId = Guid.NewGuid(), becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(), coordinadorId = Guid.NewGuid(), inicio = "2027-02-01", fin = "2027-02-10",
                urgente = true, instante = DateTimeOffset.UtcNow
            }), 2),
            (Sobre("SolicitudDePausaRetirada", new
            {
                solicitudId = Guid.NewGuid(), becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(),
                programaId = ApiDePrueba.ProgramaConCoordinador, coordinadorId = Guid.Empty, instante = DateTimeOffset.UtcNow
            }), 2),
            (Sobre("PausaAprobada", new
            {
                solicitudId = Guid.NewGuid(), becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(), coordinadorId = Guid.NewGuid(), inicio = "2027-02-01", fin = "2027-02-10",
                instante = DateTimeOffset.UtcNow, motivo = "Pausa solicitada aprobada", accionEsperada = "presentar constancia"
            }), 3),
            (Sobre("PausaRechazada", new
            {
                solicitudId = Guid.NewGuid(), becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(), coordinadorId = Guid.NewGuid(), inicio = "2027-02-01", fin = "2027-02-10",
                motivo = "Documento ilegible", instante = DateTimeOffset.UtcNow
            }), 1),
            (Sobre("PausaNoAplicada", new
            {
                solicitudId = Guid.NewGuid(), becaId = Guid.NewGuid(),
                programaId = ApiDePrueba.ProgramaConCoordinador, coordinadorId = Guid.Empty,
                inicio = "2027-02-01", fin = "2027-02-10", causa = "Plazo vencido", avisarCoordinador = true,
                instante = DateTimeOffset.UtcNow
            }), 1)
        };
        foreach (var (sobre, _) in eventos)
            await Publicar(sobre);
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        foreach (var (sobre, avisosEsperados) in eventos)
        {
            var avisos = await db.Notificaciones.AsNoTracking()
                .Where(n => n.EventoOrigen.Id == sobre.eventoId && n.Tipo == sobre.tipo).ToListAsync();
            avisos.Should().HaveCount(avisosEsperados, $"el evento {sobre.tipo} debe generar sus avisos");
            avisos.Should().OnlyContain(n => !n.Contenido.QueOcurrio.Contains("obtenido")
                && !n.Contenido.QueOcurrio.Contains("promedio", StringComparison.OrdinalIgnoreCase)
                && !n.Contenido.QueOcurrio.Contains("Justificación interna")
                && !n.Contenido.QueOcurrio.Contains("12.5"));
        }
        var concluida = eventos.Single(e => e.Sobre.tipo == "BecaConcluida").Sobre;
        var avisosConcluida = await db.Notificaciones.AsNoTracking()
            .Where(n => n.EventoOrigen.Id == concluida.eventoId && n.Tipo == "BecaConcluida").ToListAsync();
        avisosConcluida.Should().OnlyContain(n => n.EventoOrigen.Nombre == "BecaConcluida");
    }

    private static SobreDePrueba Sobre(string tipo, object contenido) =>
        new(Guid.NewGuid(), tipo, "Ascenso.Pruebas", DateTimeOffset.UtcNow, "prueba", contenido);

    private async Task Publicar(SobreDePrueba sobre) =>
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);

    private Task ProcesarBandeja() => _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

    private Task EnviarPendientes() => _api.Services.GetRequiredService<TrabajoEnviarNotificaciones>().EnviarPendientes();

    private async Task<Guid> IdDeLaNotificacionDe(Guid eventoId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var notificaciones = await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>()
            .Notificaciones.AsNoTracking().ToListAsync();
        return notificaciones.Single(n => n.EventoOrigen.Id == eventoId).Id.Valor;
    }

    private sealed record SobreDePrueba(Guid eventoId, string tipo, string origen, DateTimeOffset ocurridoEn, string correlacion, object contenido);
}
