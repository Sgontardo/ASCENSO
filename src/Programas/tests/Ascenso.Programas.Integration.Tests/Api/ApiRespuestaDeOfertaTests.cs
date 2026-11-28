using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-35 tareas 4.1 y 5.1: responder la oferta de extremo a extremo (CA-35.1 a CA-35.5, FA-5).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiRespuestaDeOfertaTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiRespuestaDeOfertaTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private sealed record OfertaDePrueba(Guid OfertaId, Guid ProgramaId, Guid PostulanteId, Guid PostulacionId);

    /// <summary>Programa Vigente, postulación seleccionada por el Área 2 y oferta emitida por el Coordinador.</summary>
    private async Task<OfertaDePrueba> OfertaEmitidaAsync(bool exigeCompromiso = false, Guid? postulante = null, int cupo = 2)
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo, null, false, universidad, exigeCompromiso);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        var postulanteId = postulante ?? Guid.NewGuid();
        (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo = "RankingEmitido", origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu35",
            contenido = new
            {
                cicloId = Guid.NewGuid(), programaId = programa.Id,
                seleccionadas = new[]
                {
                    new { postulacionId = postulacion, postulanteId, nombreDelPostulante = "Ana Pérez", identificacion = "V-12345678",
                        universidadId = universidad.Id, carreraId = carrera, periodoAcademicoId = periodo }
                }
            }
        })).EnsureSuccessStatusCode();
        var emision = await Json(await _api.Cliente("Coordinador", usuarioId: programa.CoordinadorId)
            .PostAsJsonAsync($"/api/programas/{programa.Id}/ofertas", new { postulacionIds = new[] { postulacion } }));
        return new OfertaDePrueba(emision.GetProperty("emitidas")[0].GetProperty("ofertaId").GetGuid(), programa.Id, postulanteId, postulacion);
    }

    private HttpClient Postulante(OfertaDePrueba o) => _api.Cliente("Postulante", con2FA: false, usuarioId: o.PostulanteId);

    [Fact]
    public async Task CA351_AceptarSinCompromiso_OfertaAceptada_BecarioYEventoParaElArea5()
    {
        var o = await OfertaEmitidaAsync();

        var r = await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null);

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        var aceptacion = await Json(r);
        aceptacion.GetProperty("compromisoPendiente").GetBoolean().Should().BeFalse();
        var becaId = aceptacion.GetProperty("becaId").GetGuid();

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.Ofertas.AsNoTracking().SingleAsync(x => x.Id == o.OfertaId)).Estado.Should().Be(EstadoOferta.Aceptada);
        (await db.Becarios.AsNoTracking().SingleAsync(b => b.PostulanteId == o.PostulanteId)).Identificacion.Should().Be("V-12345678");
        var mensajes = await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "OfertaAceptada").Select(m => m.Contenido).ToListAsync();
        mensajes.Should().Contain(c => c.Contains(becaId.ToString()) && c.Contains("\"exigeCompromiso\": false"));
        (await db.Compromisos.AnyAsync(c => c.BecaId == becaId)).Should().BeFalse();

        var consulta = await Json(await Postulante(o).GetAsync($"/api/programas/ofertas/{o.OfertaId}"));
        consulta.GetProperty("estado").GetString().Should().Be("Aceptada");
    }

    [Fact]
    public async Task CA352_AceptarConCompromiso_PendienteYSinDesembolsos()
    {
        var o = await OfertaEmitidaAsync(exigeCompromiso: true);

        var aceptacion = await Json(await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null));

        aceptacion.GetProperty("compromisoPendiente").GetBoolean().Should().BeTrue();
        using var scope = _api.Services.CreateScope();
        var compromiso = await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Compromisos.AsNoTracking()
            .SingleAsync(c => c.BecaId == aceptacion.GetProperty("becaId").GetGuid());
        (compromiso.Estado, compromiso.HabilitaDesembolsos).Should().Be((EstadoCompromiso.Pendiente, false));
        compromiso.TextoDeObligaciones.Should().Contain("Me comprometo");
    }

    [Fact]
    public async Task CA353_CA355_Rechazar_LiberaLaReserva_YLaPostulacionNoCambia()
    {
        var o = await OfertaEmitidaAsync(cupo: 2);
        var antes = await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{o.ProgramaId}/reservas"));
        antes.GetProperty("comprometido").GetDecimal().Should().Be(1_200m);

        var r = await Postulante(o).PostAsJsonAsync($"/api/programas/ofertas/{o.OfertaId}/rechazo", new { motivo = "Acepté otra beca" });

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(r)).GetProperty("montoLiberado").GetDecimal().Should().Be(1_200m);
        var despues = await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{o.ProgramaId}/reservas"));
        (despues.GetProperty("comprometido").GetDecimal(), despues.GetProperty("cupoDisponible").GetInt32()).Should().Be((0m, 2));

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var tipos = (await db.Set<MensajeDeOutbox>().AsNoTracking().Select(m => new { m.Tipo, m.Contenido }).ToListAsync())
            .Where(m => m.Contenido.Contains(o.PostulacionId.ToString())).Select(m => m.Tipo).ToList();
        tipos.Should().Contain("OfertaRechazada").And.NotContain(t => t.StartsWith("Postulacion"));             // CA-35.5
    }

    [Fact]
    public async Task FA5_RespuestaRepetida_409_OfertaAjena_403_Inexistente_404()
    {
        var o = await OfertaEmitidaAsync();
        await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null);

        var repetida = await Postulante(o).PostAsJsonAsync($"/api/programas/ofertas/{o.OfertaId}/rechazo", new { motivo = (string?)null });
        repetida.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(repetida)).GetProperty("title").GetString().Should().Be("Oferta.YaRespondida");

        var ajeno = _api.Cliente("Postulante", con2FA: false, usuarioId: Guid.NewGuid());
        (await ajeno.PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ajeno.GetAsync($"/api/programas/ofertas/{o.OfertaId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Postulante(o).PostAsync($"/api/programas/ofertas/{Guid.NewGuid()}/aceptacion", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.Cliente("Coordinador").PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BecarioUnico_AunqueAcepteDosOfertas()
    {
        var postulante = Guid.NewGuid();
        var primera = await OfertaEmitidaAsync(postulante: postulante);
        await Postulante(primera).PostAsync($"/api/programas/ofertas/{primera.OfertaId}/aceptacion", null);

        using (var scope = _api.Services.CreateScope())
        {
            // Para emitir otra oferta al mismo postulante sin chocar con el no doble beneficio (cobertura total), se cierran la primera oferta y su beca.
            await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Database
                .ExecuteSqlInterpolatedAsync($"UPDATE programas.ofertas_de_beca SET estado = 'Expirada' WHERE id = {primera.OfertaId}");
            await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Database
                .ExecuteSqlInterpolatedAsync($"UPDATE programas.historial_becas SET estado = 'Concluida' WHERE postulante_id = {postulante}");
        }
        var segunda = await OfertaEmitidaAsync(postulante: postulante);
        var r = await Json(await Postulante(segunda).PostAsync($"/api/programas/ofertas/{segunda.OfertaId}/aceptacion", null));

        using var lectura = _api.Services.CreateScope();
        var db = lectura.ServiceProvider.GetRequiredService<BecasDbContext>();
        var becario = await db.Becarios.AsNoTracking().SingleAsync(b => b.PostulanteId == postulante);
        r.GetProperty("becarioId").GetGuid().Should().Be(becario.Id);
    }
}
