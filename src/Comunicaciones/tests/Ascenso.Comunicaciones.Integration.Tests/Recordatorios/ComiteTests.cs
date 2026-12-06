using System.Net;
using System.Net.Http.Json;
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
    public async Task LaDireccionCambiaLasHorasDelComite()
    {
        var ruta = $"api/comunicaciones/programas/{Guid.NewGuid()}/politica-de-comunicacion/antelaciones-del-comite";
        var respuesta = await _api.ClienteDe("Direccion").PutAsJsonAsync(ruta, new { horas = new[] { 12, 48 } });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadFromJsonAsync<PoliticaDeComunicacionDto>(ApiJson.Opciones))!
            .AntelacionesDelComite.Should().Equal(48, 12);
        (await _api.ClienteDe("Direccion").PutAsJsonAsync(ruta, new { horas = new[] { 0 } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task Publicar(string tipo, object contenido) =>
        (await _api.CreateClient().PostAsJsonAsync("internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo, origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "prueba", contenido
        })).StatusCode.Should().Be(HttpStatusCode.OK);
}
