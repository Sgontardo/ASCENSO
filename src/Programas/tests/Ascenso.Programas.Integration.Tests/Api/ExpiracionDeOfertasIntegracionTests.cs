using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-36 tarea 4.1: expiración de extremo a extremo sobre PostgreSQL (CA-36.1, CA-36.3, CA-36.4).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ExpiracionDeOfertasIntegracionTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ExpiracionDeOfertasIntegracionTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private sealed record OfertaDePrueba(Guid OfertaId, Guid ProgramaId, Guid PostulanteId, Guid CicloId);

    private async Task<OfertaDePrueba> OfertaEmitidaAsync()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, 2, null, false, universidad);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo = "RankingEmitido", origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu36",
            contenido = new
            {
                cicloId, programaId = programa.Id,
                seleccionadas = new[]
                {
                    new { postulacionId = postulacion, postulanteId = postulante, nombreDelPostulante = "Ana Pérez", identificacion = "V-12345678",
                        universidadId = universidad.Id, carreraId = carrera, periodoAcademicoId = periodo }
                }
            }
        })).EnsureSuccessStatusCode();
        var emision = await Json(await _api.Cliente("Coordinador", usuarioId: programa.CoordinadorId)
            .PostAsJsonAsync($"/api/programas/{programa.Id}/ofertas", new { postulacionIds = new[] { postulacion } }));
        return new OfertaDePrueba(emision.GetProperty("emitidas")[0].GetProperty("ofertaId").GetGuid(), programa.Id, postulante, cicloId);
    }

    /// <summary>Simula que la fecha límite ya pasó (el proceso usa la hora del servidor).</summary>
    private async Task VencerAsync(Guid oferta)
    {
        using var scope = _api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Database
            .ExecuteSqlInterpolatedAsync($"UPDATE programas.ofertas_de_beca SET fecha_limite_de_respuesta = {DateTimeOffset.UtcNow.AddMinutes(-1)} WHERE id = {oferta}");
    }

    private async Task<int> CorrerProcesoAsync()
    {
        using var scope = _api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ExpiracionDeOfertas>().ExpirarVencidasAsync(CancellationToken.None);
    }

    private async Task<decimal> ComprometidoAsync(Guid programa)
        => (await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{programa}/reservas"))).GetProperty("comprometido").GetDecimal();

    [Fact]
    public async Task CA361_CA364_ExpiraYLiberaUnaSolaVez()
    {
        var o = await OfertaEmitidaAsync();
        (await ComprometidoAsync(o.ProgramaId)).Should().Be(1_200m);
        await VencerAsync(o.OfertaId);

        (await CorrerProcesoAsync()).Should().BeGreaterThanOrEqualTo(1);
        await CorrerProcesoAsync();

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.Ofertas.AsNoTracking().SingleAsync(x => x.Id == o.OfertaId)).Estado.Should().Be(EstadoOferta.Expirada);
        (await ComprometidoAsync(o.ProgramaId)).Should().Be(0m);
        var mensajes = await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "PresupuestoLiberado" || m.Tipo == "OfertaExpirada")
            .Select(m => new { m.Tipo, m.Contenido }).ToListAsync();
        mensajes.Count(m => m.Tipo == "PresupuestoLiberado" && m.Contenido.Contains(o.OfertaId.ToString())).Should().Be(1);
        var mensaje = mensajes.Single(m => m.Tipo == "OfertaExpirada" && m.Contenido.Contains(o.OfertaId.ToString()));
        var evento = JsonSerializer.Deserialize<JsonElement>(mensaje.Contenido);
        evento.GetProperty("cicloId").GetGuid().Should().Be(o.CicloId);
        evento.GetProperty("montoLiberado").GetDecimal().Should().Be(1_200m);
    }

    [Fact]
    public async Task CA363_AceptadaATiempo_NoExpira()
    {
        var o = await OfertaEmitidaAsync();
        (await _api.Cliente("Postulante", con2FA: false, usuarioId: o.PostulanteId).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null))
            .EnsureSuccessStatusCode();
        await VencerAsync(o.OfertaId);

        await CorrerProcesoAsync();

        using var scope = _api.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Ofertas.AsNoTracking().SingleAsync(x => x.Id == o.OfertaId))
            .Estado.Should().Be(EstadoOferta.Aceptada);
        (await ComprometidoAsync(o.ProgramaId)).Should().Be(1_200m);
    }

    [Fact]
    public async Task EnPlazo_NoExpira_YElTrabajoEstaRegistrado()
    {
        var o = await OfertaEmitidaAsync();

        await CorrerProcesoAsync();

        using var scope = _api.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Ofertas.AsNoTracking().SingleAsync(x => x.Id == o.OfertaId))
            .Estado.Should().Be(EstadoOferta.Emitida);
        scope.ServiceProvider.GetRequiredService<TrabajoExpirarOfertas>().Should().NotBeNull();
    }
}
