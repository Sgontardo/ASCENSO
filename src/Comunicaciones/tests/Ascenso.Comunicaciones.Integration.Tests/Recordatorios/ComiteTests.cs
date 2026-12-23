using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Recordatorios;

/// <summary>HU-64 de punta a punta con los eventos que publica Evaluación (ids tipados como { valor }).</summary>
public sealed class ComiteTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ComiteTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task UnLoteDeAsignaciones_UnSoloAvisoYA24HorasRecordatorioUrgenteConCopiaAlCoordinador()
    {
        var evaluador = Guid.NewGuid();
        var ciclo = Guid.NewGuid();
        var cierre = DateTimeOffset.UtcNow.AddHours(23);
        for (var i = 0; i < 3; i++)
            await Publicar("EvaluadorAsignado", new
            {
                evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = ApiDePrueba.ProgramaConCoordinador },
                cicloId = new { valor = ciclo }, postulacionId = new { valor = Guid.NewGuid() },
                evaluadorId = new { valor = evaluador }, fechaLimite = cierre
            });
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        var trabajo = _api.Services.GetRequiredService<TrabajoAvisosYRecordatoriosDelComite>();
        (await trabajo.Procesar()).Should().Be((0, 0), "el lote sigue abierto y la asignación es posterior a las 24 horas");

        await using (var alcance = _api.Services.CreateAsyncScope())
            await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Plazos
                .Where(p => p.ResponsableId == evaluador)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.UltimaAsignacionEn, DateTimeOffset.UtcNow.AddMinutes(-2)));
        (await trabajo.Procesar()).Should().Be((1, 0));

        // Como si las asignaciones hubieran sido hace dos días: ahora sí corresponde el recordatorio de 24 horas.
        await using (var alcance = _api.Services.CreateAsyncScope())
            await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Plazos
                .Where(p => p.ResponsableId == evaluador)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.CreadoEn, DateTimeOffset.UtcNow.AddDays(-2)));
        (await trabajo.Procesar()).Should().Be((0, 1));
        (await trabajo.Procesar()).Should().Be((0, 0));

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var notificaciones = await db.Notificaciones.AsNoTracking().ToListAsync();
            notificaciones.Should().ContainSingle(n => n.Destinatario.CuentaId.Valor == evaluador
                                                       && n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones)
                .Which.Contenido.QueOcurrio.Should().Contain("3 postulaciones");
            notificaciones.Should().ContainSingle(n => n.Destinatario.CuentaId.Valor == evaluador
                                                       && n.Tipo == ContenidoDeRecordatorios.TipoRecordatorioUrgenteDelComite);
            notificaciones.Should().Contain(n => n.Destinatario.CuentaId.Valor == ApiDePrueba.CoordinadorDelPrograma
                                                 && n.Tipo == ContenidoDeRecordatorios.TipoCopiaAlCoordinador);
            (await db.Bitacora.AsNoTracking().Where(b => b.Evento.Contains(nameof(RecordatorioAlComiteEnviado))).ToListAsync())
                .Should().Contain(b => b.Datos.Contains(evaluador.ToString()));
        }
    }

    [Fact]
    public async Task HorasDelComite_Direccion_LasCambia()
    {
        var ruta = $"api/comunicaciones/programas/{Guid.NewGuid()}/politica-de-comunicacion/antelaciones-del-comite";
        var respuesta = await _api.ClienteDe("Direccion").PutAsJsonAsync(ruta, new { horas = new[] { 12, 48 } });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadFromJsonAsync<PoliticaDeComunicacionDto>(ApiJson.Opciones))!
            .AntelacionesDelComite.Should().Equal(48, 12);
        (await _api.ClienteDe("Direccion").PutAsJsonAsync(ruta, new { horas = new[] { 0 } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task HU_64_DosLotesDistintosPersistidosEnJsonb_GeneranDosAvisosSeparados()
    {
        var evaluador = Guid.NewGuid();
        var ciclo = Guid.NewGuid();
        var cierre = DateTimeOffset.UtcNow.AddHours(23);
        var loteA = Guid.NewGuid();
        var loteB = Guid.NewGuid();
        for (var i = 0; i < 2; i++)
            await Publicar("EvaluadorAsignado", new
            {
                evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = ApiDePrueba.ProgramaConCoordinador },
                cicloId = new { valor = ciclo }, postulacionId = new { valor = Guid.NewGuid() },
                evaluadorId = new { valor = evaluador }, fechaLimite = cierre, loteId = loteA
            });
        await Publicar("EvaluadorAsignado", new
        {
            evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = ApiDePrueba.ProgramaConCoordinador },
            cicloId = new { valor = ciclo }, postulacionId = new { valor = Guid.NewGuid() },
            evaluadorId = new { valor = evaluador }, fechaLimite = cierre, loteId = loteB
        });
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        Guid plazoId;
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(
                p => p.ResponsableId == evaluador && p.Tipo == TipoDePlazo.RevisionDelComite);
            plazoId = plazo.Id.Valor;
            plazo.AsignacionesSinAvisar.Should().Be(3);

            var json = await LeerJsonLotes(db, plazoId);
            using var documento = JsonDocument.Parse(json);
            documento.RootElement.ValueKind.Should().Be(JsonValueKind.Array);
            documento.RootElement.GetArrayLength().Should().Be(2);
            var lotes = documento.RootElement.EnumerateArray().ToList();
            lotes.Should().Contain(l => l.GetProperty("loteId").GetGuid() == loteA
                                        && l.GetProperty("evaluaciones").GetArrayLength() == 2);
            lotes.Should().Contain(l => l.GetProperty("loteId").GetGuid() == loteB
                                        && l.GetProperty("evaluaciones").GetArrayLength() == 1);

            var viejo = DateTimeOffset.UtcNow.AddMinutes(-2);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE comunicaciones.plazo
                SET lotes_sin_avisar = COALESCE((
                    SELECT jsonb_agg(lote || jsonb_build_object('ultimaAsignacionEn', to_jsonb({viejo})))
                    FROM jsonb_array_elements(lotes_sin_avisar) AS lote
                ), '[]'::jsonb)
                WHERE id = {plazoId}
                """);
        }

        (await _api.Services.GetRequiredService<TrabajoAvisosYRecordatoriosDelComite>().Procesar())
            .Should().Be((1, 0));

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var notificaciones = (await db.Notificaciones.AsNoTracking()
                    .Where(n => n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones).ToListAsync())
                .Where(n => n.Destinatario.CuentaId.Valor == evaluador).ToList();
            notificaciones.Should().HaveCount(2);
            notificaciones.Select(n => n.EventoOrigen.Id).Should().OnlyHaveUniqueItems();
            notificaciones.Should().Contain(n => n.Contenido.QueOcurrio.Contains("2 postulaciones"));
            notificaciones.Should().Contain(n => n.Contenido.QueOcurrio.Contains("1 postulación"));
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(
                p => p.ResponsableId == evaluador && p.Tipo == TipoDePlazo.RevisionDelComite);
            plazo.AsignacionesSinAvisar.Should().Be(0);
            plazo.AvisosEnviados.Should().Be(2);
            (await LeerJsonLotes(db, plazoId)).Should().Be("[]");
        }
    }

    [Fact]
    public async Task HU_64_SinLoteId_PersisteLoteNuloEnJsonbYUsaElRespaldoPorVentana()
    {
        var evaluador = Guid.NewGuid();
        var ciclo = Guid.NewGuid();
        var cierre = DateTimeOffset.UtcNow.AddHours(23);
        for (var i = 0; i < 2; i++)
            await Publicar("EvaluadorAsignado", new
            {
                evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = ApiDePrueba.ProgramaConCoordinador },
                cicloId = new { valor = ciclo }, postulacionId = new { valor = Guid.NewGuid() },
                evaluadorId = new { valor = evaluador }, fechaLimite = cierre
            });
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        Guid plazoId;
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(
                p => p.ResponsableId == evaluador && p.Tipo == TipoDePlazo.RevisionDelComite);
            plazoId = plazo.Id.Valor;
            var json = await LeerJsonLotes(db, plazoId);
            using var documento = JsonDocument.Parse(json);
            documento.RootElement.GetArrayLength().Should().Be(1);
            var lote = documento.RootElement[0];
            lote.GetProperty("loteId").ValueKind.Should().Be(JsonValueKind.Null);
            lote.GetProperty("evaluaciones").GetArrayLength().Should().Be(2);

            await db.Plazos.Where(p => p.ResponsableId == evaluador)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.UltimaAsignacionEn, DateTimeOffset.UtcNow.AddMinutes(-2)));
        }

        (await _api.Services.GetRequiredService<TrabajoAvisosYRecordatoriosDelComite>().Procesar())
            .Should().Be((1, 0));

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var notificacion = (await db.Notificaciones.AsNoTracking()
                    .Where(n => n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones).ToListAsync())
                .Where(n => n.Destinatario.CuentaId.Valor == evaluador)
                .Should().ContainSingle().Subject;
            notificacion.Contenido.QueOcurrio.Should().Contain("2 postulaciones");
            var clave = new Guid(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes($"{plazoId:N}|aviso|1")).AsSpan(0, 16));
            notificacion.EventoOrigen.Id.Should().Be(clave);
            (await LeerJsonLotes(db, plazoId)).Should().Be("[]");
            var plazo = await db.Plazos.AsNoTracking().SingleAsync(p => p.ResponsableId == evaluador);
            plazo.AsignacionesSinAvisar.Should().Be(0);
            plazo.AvisosEnviados.Should().Be(1);
        }
    }

    private static async Task<string> LeerJsonLotes(ComunicacionesDbContext db, Guid plazoId)
    {
        var conexion = db.Database.GetDbConnection();
        var estabaCerrada = conexion.State != System.Data.ConnectionState.Open;
        if (estabaCerrada) await conexion.OpenAsync();
        try
        {
            await using var comando = conexion.CreateCommand();
            comando.CommandText = "SELECT lotes_sin_avisar::text FROM comunicaciones.plazo WHERE id = @id";
            var parametro = comando.CreateParameter();
            parametro.ParameterName = "@id";
            parametro.Value = plazoId;
            comando.Parameters.Add(parametro);
            return (string)(await comando.ExecuteScalarAsync())!;
        }
        finally
        {
            if (estabaCerrada) await conexion.CloseAsync();
        }
    }

    private async Task Publicar(string tipo, object contenido) =>
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo, origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "prueba", contenido
        })).StatusCode.Should().Be(HttpStatusCode.OK);
}
