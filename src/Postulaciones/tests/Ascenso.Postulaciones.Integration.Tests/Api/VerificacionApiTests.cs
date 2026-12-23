using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Infrastructure.Trabajos;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class VerificacionApiTests(BaseDeDatosFixture bd)
{
    private readonly Guid _coordinador = Guid.NewGuid();
    private readonly Guid _programa = Guid.NewGuid();
    private readonly Reloj _reloj = new();
    private readonly RankingControlado _ranking = new();

    [Fact]
    public async Task RevisaLaVersionVigenteYPublicaUnaSolaDecisionConPlazoPropio()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, postulacion) = await SembrarAsync(db);
        using var cliente = host.CreateClient();
        Token(cliente, _coordinador, "Coordinador", segundoFactor: true);

        var bandeja = await cliente.GetFromJsonAsync<FilaDeVerificacion[]>($"/ciclos/{ciclo}/verificacion");
        Assert.Equal(2, Assert.Single(bandeja!).Cargados);
        var detalleRuta = $"/postulaciones/{postulacion.Id}/verificacion";
        var detalle = (await cliente.GetFromJsonAsync<DetalleDeVerificacion>(detalleRuta))!;
        Assert.Equal("Admitido", detalle.CondicionAcademica);
        Assert.Equal(postulacion.FechaLimitePropia, detalle.FechaLimite);
        Assert.False(detalle.DocumentacionVerificada);

        var documentos = $"/postulaciones/{postulacion.Id}/documentos";
        Assert.Equal(HttpStatusCode.Conflict, (await cliente.PostAsJsonAsync(
            $"{documentos}/ConstanciaAcademica/versiones/1/aprobacion", new { acreditaCondicion = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsync(
            $"{documentos}/ConstanciaAcademica/versiones/2/aprobacion", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsJsonAsync(
            $"{documentos}/Referencia/versiones/1/rechazo", new { motivo = "  " })).StatusCode);
        var decisiones = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            cliente.PostAsJsonAsync($"{documentos}/ConstanciaAcademica/versiones/2/aprobacion", new { acreditaCondicion = true })));
        Assert.Single(decisiones, d => d.StatusCode == HttpStatusCode.OK);
        Assert.Single(decisiones, d => d.StatusCode == HttpStatusCode.UnprocessableEntity);

        var rechazo = await cliente.PostAsJsonAsync($"{documentos}/Referencia/versiones/1/rechazo",
            new { motivo = "  Falta el sello  " });
        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        detalle = (await rechazo.Content.ReadFromJsonAsync<DetalleDeVerificacion>())!;
        Assert.True(detalle.DocumentacionVerificada);
        Assert.Contains(detalle.Documentos.Single(d => d.Obligatorio).Versiones, v => !v.Vigente && v.MotivoRechazo == "No acredita la admisión.");
        Assert.Equal(EstadoPostulacion.EnVerificacion,
            await db.Postulaciones.Where(p => p.Id == postulacion.Id).Select(p => p.Estado).SingleAsync());
        Assert.Equal(1, await db.Outbox.CountAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoAprobado"));
        var mensaje = await db.Outbox.SingleAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoRechazado");
        using var datos = JsonDocument.Parse(mensaje.DatosJson);
        Assert.Equal("Falta el sello", datos.RootElement.GetProperty("motivo").GetString());
        Assert.Equal(detalle.FechaLimite, datos.RootElement.GetProperty("fechaLimiteSubsanacion").GetDateTimeOffset());
        _reloj.AhoraUtc = detalle.FechaLimite;
        var vencida = await cliente.PostAsync($"{documentos}/Referencia/versiones/1/aprobacion", null);
        Assert.Contains("Verificacion.PlazoVencido", await vencida.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RechazaUnaDecisionMientrasSeConfirmaElReemplazoBajoElMismoBloqueo()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (_, postulacion) = await SembrarAsync(db);
        using var cliente = host.CreateClient();
        Token(cliente, _coordinador, "Coordinador", segundoFactor: true);
        var documento = postulacion.Documentos.Single(d => d.Obligatorio);

        // Representa el reemplazo de HU-09 con el bloqueo compartido por las operaciones documentales.
        await using var transaccion = await db.Database.BeginTransactionAsync();
        Assert.True(await PostulacionesPersistencia.BloquearFilaAsync(db, postulacion.Id, null, default));
        var decision = cliente.PostAsJsonAsync($"/postulaciones/{postulacion.Id}/documentos/{documento.Id}/versiones/2/aprobacion",
            new { acreditaCondicion = true });
        await db.VersionesDeDocumento.Where(v => v.DocumentoId == documento.Id && v.Vigente)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Vigente, false));
        db.VersionesDeDocumento.Add(new VersionDeDocumentoRegistro
        {
            Id = Guid.NewGuid(), DocumentoId = documento.Id, Numero = 3, Vigente = true, CargadaEn = _reloj.AhoraUtc
        });
        await db.SaveChangesAsync();
        await transaccion.CommitAsync();

        using var respuesta = await decision;
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("versionVigente", await respuesta.Content.ReadAsStringAsync());
        Assert.False(await db.Outbox.AnyAsync(o => o.ProgramaId == _programa && o.Nombre == "DocumentoAprobado"));
    }

    [Theory]
    [InlineData(false, "evaluacion-prueba")]
    [InlineData(true, "administracion-prueba")]
    public async Task ElConflictoFiltraLaBandejaYBloqueaElAccesoDirecto(bool sobreComun, string servicio)
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, postulacion) = await SembrarAsync(db);
        using var cliente = host.CreateClient();
        var ruta = $"/ciclos/{ciclo}/verificacion";
        Token(cliente, _coordinador, "MiembroDelComite", segundoFactor: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
        Token(cliente, _coordinador, "Coordinador de programa");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
        Token(cliente, Guid.NewGuid(), "Coordinador", segundoFactor: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);

        var eventoId = Guid.NewGuid();
        object evento = sobreComun
            ? new { eventoId, tipo = "ConflictoDeInteresDeclarado", origen = "Ascenso.Administracion", ocurridoEn = _reloj.AhoraUtc,
                contenido = new { declaranteId = _coordinador, postulanteId = postulacion.PostulanteId } }
            : new { eventoId, nombre = "ConflictoDeInteresDeclarado", version = 1, ocurridoEn = _reloj.AhoraUtc,
                datos = new { evaluadorId = _coordinador, postulanteId = postulacion.PostulanteId } };
        const string eventos = "/integracion/eventos/conflictos-de-interes";
        Token(cliente, Guid.NewGuid(), "ServicioInterno", servicio: "otro-cliente");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsJsonAsync(eventos, evento)).StatusCode);
        Token(cliente, Guid.NewGuid(), "ServicioInterno", servicio: servicio);
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostAsJsonAsync(eventos, evento)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostAsJsonAsync(eventos, evento)).StatusCode);
        Assert.Equal(1, await db.ConflictosDeInteres.CountAsync(c => c.DeclaranteId == _coordinador));
        Token(cliente, _coordinador, "Coordinador", segundoFactor: true);
        Assert.Empty((await cliente.GetFromJsonAsync<FilaDeVerificacion[]>(ruta))!);
        var bloqueo = await cliente.GetAsync($"/postulaciones/{postulacion.Id}/verificacion");
        Assert.Equal(HttpStatusCode.Forbidden, bloqueo.StatusCode);
        Assert.Contains("Verificacion.ConflictoDeInteres", await bloqueo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync($"/postulaciones/{postulacion.Id}/documentos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(
            $"/postulaciones/{postulacion.Id}/documentos/ConstanciaAcademica/versiones/2/enlace")).StatusCode);
    }

    [Fact]
    public async Task ReabreConPlazoPropioYVuelveAAdmitirTrasReevaluarSinAlterarVersionesNiBitacora()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, post) = await SembrarAsync(db, noElegible: true);
        using var cliente = host.CreateClient();
        var detalleRuta = $"/postulaciones/{post.Id}/verificacion";
        var ruta = $"/postulaciones/{post.Id}/anulacion-no-elegible";
        var fecha = _reloj.AhoraUtc.AddDays(2);
        var reapertura = new { justificacion = "Recibió el documento tarde", destino = "Reabrir", fechaLimite = fecha };
        Token(cliente, _coordinador, "Coordinador");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsJsonAsync(ruta, reapertura)).StatusCode);
        Token(cliente, Guid.NewGuid(), "Coordinador", segundoFactor: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsJsonAsync(ruta, reapertura)).StatusCode);
        Token(cliente, _coordinador, "Coordinador", segundoFactor: true);

        var detalle = (await cliente.GetFromJsonAsync<DetalleDeVerificacion>(detalleRuta))!;
        Assert.True(detalle.Anulacion!.Disponible);
        Assert.Equal("NoElegible", detalle.Estado);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsJsonAsync(ruta,
            new { justificacion = " ", destino = "Admitir" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.PostAsJsonAsync(ruta,
            new { justificacion = "Motivo", destino = "Reabrir", fechaLimite = _reloj.AhoraUtc })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.PostAsJsonAsync(ruta, reapertura)).StatusCode);
        var reabierto = (await cliente.GetFromJsonAsync<DetalleDeVerificacion>(detalleRuta))!;
        Assert.Equal("EnVerificacion", reabierto.Estado);
        Assert.Equal(fecha, reabierto.FechaLimite);
        Assert.Null(reabierto.MotivoNoElegible);
        Assert.Equal(detalle.Documentos[0].Versiones.Select(v => v.Numero), reabierto.Documentos[0].Versiones.Select(v => v.Numero));
        using var titular = host.CreateClient();
        var cuenta = Guid.Parse(await db.Postulantes.Where(p => p.Id == post.PostulanteId).Select(p => p.CuentaId).SingleAsync());
        Token(titular, cuenta, "Postulante");
        var documentos = await titular.GetFromJsonAsync<DocumentosDto>($"/postulaciones/{post.Id}/documentos");
        var obligatorio = documentos!.Documentos.Single(d => d.Obligatorio);
        Assert.True(obligatorio.PuedeSubsanar);
        var documentoRuta = $"/postulaciones/{post.Id}/documentos/{obligatorio.Id}";
        using (var formulario = new MultipartFormDataContent())
        {
            var archivo = new ByteArrayContent("%PDF- prueba"u8.ToArray());
            archivo.Headers.ContentType = new("application/pdf");
            formulario.Add(archivo, "archivo", "constancia.pdf");
            using var reemplazo = await titular.PostAsync($"{documentoRuta}/subsanacion", formulario);
            Assert.Equal(HttpStatusCode.Created, reemplazo.StatusCode);
        }
        var actualizado = (await titular.GetFromJsonAsync<DocumentosDto>($"/postulaciones/{post.Id}/documentos"))!
            .Documentos.Single(d => d.Id == obligatorio.Id);
        Assert.Equal(new[] { 3, 2, 1 }, actualizado.Versiones.Select(v => v.Numero));
        Assert.Equal(3, Assert.Single(actualizado.Versiones, v => v.Vigente).Numero);
        using var rechazo = await cliente.PostAsJsonAsync($"{documentoRuta}/versiones/3/rechazo", new { motivo = "Constancia ilegible" });
        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        using var evaluacion = host.CreateClient();
        Token(evaluacion, Guid.NewGuid(), "ServicioInterno", servicio: "evaluacion-prueba");
        var reserva = $"/ciclos/{ciclo}/ranking/reserva-de-emision";
        Assert.Equal(HttpStatusCode.Conflict, (await evaluacion.PostAsJsonAsync(reserva,
            new { programaId = _programa, postulaciones = Array.Empty<Guid>() })).StatusCode);
        await using (var trabajo = host.Services.CreateAsyncScope())
        {
            var job = trabajo.ServiceProvider.GetRequiredService<ResolverCompletitudVencidaJob>();
            _reloj.AhoraUtc = fecha.AddSeconds(-1);
            await job.EjecutarAsync(default);
            Assert.Equal(EstadoPostulacion.EnVerificacion, await Estado());
            _reloj.AhoraUtc = fecha;
            await job.EjecutarAsync(default);
        }
        Assert.Equal(EstadoPostulacion.NoElegible, await Estado());
        Assert.Equal(HttpStatusCode.Conflict, (await cliente.PostAsJsonAsync(ruta,
            new { justificacion = "Vista anterior", destino = "Admitir", version = detalle.Version })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.PostAsJsonAsync(ruta,
            new { justificacion = "Constancia entregada en físico", destino = "Admitir" })).StatusCode);
        Assert.Equal(EstadoPostulacion.EnEvaluacion, await Estado());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.PostAsJsonAsync(ruta, reapertura)).StatusCode);

        var eventos = await db.Bitacora.AsNoTracking().Where(b => b.EntidadId == post.Id && b.Evento == "ResultadoNoElegibleAnulado")
            .OrderBy(b => b.OcurridoEn).ToListAsync();
        Assert.Equal(2, eventos.Count);
        var admision = eventos[1];
        using var datos = JsonDocument.Parse(admision.DatosJson);
        Assert.Equal(_coordinador.ToString(), admision.Actor);
        Assert.Equal(fecha, admision.OcurridoEn);
        Assert.Equal("Constancia entregada en físico", datos.RootElement.GetProperty("justificacion").GetString());
        Assert.Equal("NoElegible", datos.RootElement.GetProperty("estadoAnterior").GetString());
        Assert.Equal("EnEvaluacion", datos.RootElement.GetProperty("estadoNuevo").GetString());
        Assert.True(await db.Outbox.AnyAsync(o => o.EventoId == admision.Id && o.PersonaId == post.PostulanteId));
        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE postulaciones.bitacora SET evento = 'Alterado' WHERE id = {admision.Id}"));
        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM postulaciones.bitacora WHERE id = {admision.Id}"));
        Assert.Equal(admision.DatosJson, await db.Bitacora.Where(b => b.Id == admision.Id).Select(b => b.DatosJson).SingleAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await evaluacion.PostAsJsonAsync(reserva,
            new { programaId = _programa, postulaciones = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await evaluacion.PostAsJsonAsync(reserva,
            new { programaId = _programa, postulaciones = new[] { post.Id } })).StatusCode);

        Task<EstadoPostulacion> Estado() => db.Postulaciones.Where(p => p.Id == post.Id).Select(p => p.Estado).SingleAsync();
    }

    [Fact]
    public async Task LaReservaConcurrenteVerificaLosExpedientesDespuesDeLaAnulacion()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, post) = await SembrarAsync(db, noElegible: true);
        using var coordinador = host.CreateClient();
        using var evaluacion = host.CreateClient();
        Token(coordinador, _coordinador, "Coordinador", segundoFactor: true);
        Token(evaluacion, Guid.NewGuid(), "ServicioInterno", servicio: "evaluacion-prueba");
        var consultaIniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var continuar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _ranking.AlConsultar = async ct =>
        {
            consultaIniciada.SetResult();
            await continuar.Task.WaitAsync(ct);
        };

        var anular = coordinador.PostAsJsonAsync($"/postulaciones/{post.Id}/anulacion-no-elegible",
            new { justificacion = "Constancia física", destino = "Admitir" });
        Task<HttpResponseMessage> reservar;
        try
        {
            await consultaIniciada.Task.WaitAsync(TimeSpan.FromSeconds(10));
            reservar = evaluacion.PostAsJsonAsync($"/ciclos/{ciclo}/ranking/reserva-de-emision",
                new { programaId = _programa, postulaciones = Array.Empty<Guid>() });
        }
        finally { continuar.SetResult(); }
        Assert.Equal(HttpStatusCode.OK, (await anular).StatusCode);
        var respuesta = await reservar;
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("Emision.PostulacionesDesactualizadas", await respuesta.Content.ReadAsStringAsync());
        Assert.False(await db.RankingsEmitidos.AnyAsync(r => r.CicloId == ciclo));
    }

    [Fact]
    public async Task BloqueaPorReservaPorRankingAunSinEventoYPorConflictoDeInteres()
    {
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(Configurar);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, post) = await SembrarAsync(db, noElegible: true);
        using var coordinador = host.CreateClient();
        using var evaluacion = host.CreateClient();
        Token(coordinador, _coordinador, "Coordinador", segundoFactor: true);
        Token(evaluacion, Guid.NewGuid(), "ServicioInterno", servicio: "evaluacion-prueba");
        var ruta = $"/postulaciones/{post.Id}/anulacion-no-elegible";
        var solicitud = new { justificacion = "Motivo", destino = "Admitir" };
        var reserva = $"/ciclos/{ciclo}/ranking/reserva-de-emision";
        var candidatas = new { programaId = _programa, postulaciones = Array.Empty<Guid>() };
        _ranking.Emitido = true;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await coordinador.PostAsJsonAsync(ruta, solicitud)).StatusCode);
        Assert.False(await db.RankingsEmitidos.AnyAsync(r => r.CicloId == ciclo));
        _ranking.Emitido = false;
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinador.PostAsJsonAsync(reserva, candidatas)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await evaluacion.PostAsJsonAsync(reserva, candidatas)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await evaluacion.PostAsJsonAsync(reserva, candidatas)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await coordinador.PostAsJsonAsync(ruta, solicitud)).StatusCode);
        _ranking.Emitido = true;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await coordinador.PostAsJsonAsync(ruta, solicitud)).StatusCode);
        var evento = new { eventoId = Guid.NewGuid(), tipo = "RankingEmitido", ocurridoEn = _reloj.AhoraUtc,
            contenido = new { cicloId = ciclo, programaId = _programa } };
        const string proyeccion = "/integracion/eventos/ranking-emitido";
        Assert.Equal(HttpStatusCode.NoContent, (await evaluacion.PostAsJsonAsync(proyeccion, evento)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await evaluacion.PostAsJsonAsync(proyeccion, evento)).StatusCode);
        Assert.Single(await db.EventosProcesados.Where(e => e.EventoId == evento.eventoId).ToListAsync());
        Assert.Equal(evento.ocurridoEn, await db.RankingsEmitidos.Where(r => r.CicloId == ciclo).Select(r => r.EmitidoEn).SingleAsync());
        _ranking.Emitido = false;
        var detalle = (await coordinador.GetFromJsonAsync<DetalleDeVerificacion>($"/postulaciones/{post.Id}/verificacion"))!;
        Assert.False(detalle.Anulacion!.Disponible);
        Assert.Equal("El ranking del ciclo ya fue emitido.", detalle.Anulacion.Motivo);

        db.ConflictosDeInteres.Add(new() { DeclaranteId = _coordinador, PersonaId = post.PostulanteId, Desde = _reloj.AhoraUtc });
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinador.PostAsJsonAsync(ruta, solicitud)).StatusCode);
        Assert.False(await db.Bitacora.AnyAsync(b => b.EntidadId == post.Id && b.Evento == "ResultadoNoElegibleAnulado"));
    }

    private void Configurar(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["POSTULACIONES_CONFLICTOS_CLIENTES"] = "evaluacion-prueba,administracion-prueba",
                ["POSTULACIONES_EVALUACION_CLIENT_ID"] = "evaluacion-prueba" }));
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<IReloj>(_reloj);
            s.AddSingleton<IProgramasParaCiclos>(new Programas(_programa, _coordinador));
            s.AddSingleton<IRankingEmitido>(_ranking);
        });
    }

    private async Task<(Guid, PostulacionRegistro)> SembrarAsync(PostulacionesDbContext db, bool noElegible = false)
    {
        var ahora = _reloj.AhoraUtc;
        var ciclo = new CicloRegistro { Id = Guid.NewGuid(), ProgramaId = _programa, Estado = EstadoCiclo.Cerrado,
            PeriodoAcademico = "2038-1", Apertura = ahora.AddDays(-4), Cierre = ahora.AddDays(-3),
            LimiteSubsanacion = ahora.AddDays(-1), Documentos = "[]", Elegibilidad = "{}", Cupo = 2 };
        var perfil = new PostulanteRegistro { Id = Guid.NewGuid(), CuentaId = Guid.NewGuid().ToString(),
            TipoIdentificacion = "V", NumeroIdentificacion = Guid.NewGuid().ToString("N") };
        var postulacion = new PostulacionRegistro { Id = Guid.NewGuid(), ProgramaId = _programa, CicloId = ciclo.Id,
            PostulanteId = perfil.Id, Estado = EstadoPostulacion.EnVerificacion, RecibidaEn = ahora.AddDays(-4),
            Numero = $"T-{Guid.NewGuid():N}"[..15], FechaLimitePropia = ahora.AddDays(1),
            Documentos = [
                new() { Id = Guid.NewGuid(), Tipo = "ConstanciaAcademica", Obligatorio = true, Versiones = [
                    new() { Id = Guid.NewGuid(), Numero = 1, Estado = EstadoDocumento.Rechazado,
                        MotivoRechazo = "No acredita la admisión.", CargadaEn = ahora },
                    new() { Id = Guid.NewGuid(), Numero = 2, Vigente = true, CargadaEn = ahora }] },
                new() { Id = Guid.NewGuid(), Tipo = "Referencia", Versiones = [
                    new() { Id = Guid.NewGuid(), Numero = 1, Vigente = true, CargadaEn = ahora }] }] };
        db.AddRange(ciclo, perfil, postulacion);
        if (noElegible)
        {
            ciclo.CierreProcesado = ciclo.SubsanacionProcesada = true;
            postulacion.Estado = EstadoPostulacion.NoElegible;
            postulacion.FechaLimitePropia = null;
            postulacion.MotivoNoElegible = """{"motivo":"Documentación incompleta","documentos":["ConstanciaAcademica"]}""";
            postulacion.Documentos.Single(d => d.Obligatorio).Versiones.Single(v => v.Vigente).Estado = EstadoDocumento.Rechazado;
        }
        var cifrador = CifradorAesGcm.DesdeConfiguracion(bd.Configuracion(), false);
        db.CopiasDePerfil.Add(new() { PostulacionId = postulacion.Id,
            CopiaCifrada = cifrador.Cifrar("""{"condicionAcademica":"Admitido"}""") });
        await db.SaveChangesAsync();
        return (ciclo.Id, postulacion);
    }

    private void Token(HttpClient cliente, Guid cuenta, string rol, bool segundoFactor = false, string? servicio = null) =>
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(cuenta.ToString(), [rol],
            programas: [_programa], segundoFactor: segundoFactor, clienteAutorizado: servicio));

    private sealed class Reloj : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2038, 4, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class RankingControlado : IRankingEmitido
    {
        public bool Emitido { get; set; }
        public Func<CancellationToken, Task>? AlConsultar { get; set; }
        public async Task<bool> ConsultarAsync(Guid ciclo, CancellationToken ct)
        {
            if (AlConsultar is not null) await AlConsultar(ct);
            return Emitido;
        }
    }

    private sealed class Programas(Guid programa, Guid coordinador) : IProgramasParaCiclos
    {
        public Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<ProgramaParaCiclo?>(id == programa
                ? new(id, coordinador, "Vigente", 4, 4, 0, 0, new([], [], "Total", "4 periodos")) : null);
    }
}
