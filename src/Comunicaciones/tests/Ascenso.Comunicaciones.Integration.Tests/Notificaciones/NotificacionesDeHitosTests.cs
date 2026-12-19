using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Notificaciones;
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
        using var emisor = _api.CreateClient();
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

    private static SobreDePrueba Sobre(string tipo, object contenido) =>
        new(Guid.NewGuid(), tipo, "Ascenso.Pruebas", DateTimeOffset.UtcNow, "prueba", contenido);

    private async Task Publicar(SobreDePrueba sobre) =>
        (await _api.CreateClient().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);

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
