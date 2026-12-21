using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Integration.Tests.Apoyo;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// GET /internos/auditoria/documentos/{documentoId} (Tarea 5.3, §7.1 y §7.2).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class AuditoriaDocumentosApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public AuditoriaDocumentosApiTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r)
        => await r.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<(Guid BecaId, Guid ConvenioId)> DocumentosAsync()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, 2, null, false, universidad);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion")
            .GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var convenioId = detalle.GetProperty("convenios")[0].GetProperty("id").GetGuid();
        var periodo = detalle.GetProperty("costos").EnumerateArray()
            .Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo = "RankingEmitido", origen = "Ascenso.Evaluacion",
            ocurridoEn = DateTimeOffset.UtcNow, correlacion = "auditoria",
            contenido = new
            {
                cicloId = Guid.NewGuid(), programaId = programa.Id,
                seleccionadas = new[]
                {
                    new { postulacionId = postulacion, postulanteId = postulante, nombreDelPostulante = "Ana Pérez",
                        identificacion = "V-12345678", universidadId = universidad.Id, carreraId = carrera,
                        periodoAcademicoId = periodo }
                }
            }
        })).EnsureSuccessStatusCode();
        var emision = await Json(await _api.Cliente("Coordinador", usuarioId: programa.CoordinadorId)
            .PostAsJsonAsync($"/api/programas/{programa.Id}/ofertas", new { postulacionIds = new[] { postulacion } }));
        var ofertaId = emision.GetProperty("emitidas")[0].GetProperty("ofertaId").GetGuid();
        var aceptada = await _api.Cliente("Postulante", con2FA: false, usuarioId: postulante)
            .PostAsync($"/api/programas/ofertas/{ofertaId}/aceptacion", null);
        aceptada.EnsureSuccessStatusCode();
        var becaId = (await Json(aceptada)).GetProperty("becaId").GetGuid();
        return (becaId, convenioId);
    }

    [Fact]
    public async Task CartaDeOtorgamientoYConvenio_SeDescarganComoPdf()
    {
        var (becaId, convenioId) = await DocumentosAsync();
        using var reporteria = _api.Cliente("Integracion", con2FA: false, cliente: ApiDePrueba.ClienteAuditoria);

        using var carta = await reporteria.GetAsync($"/internos/auditoria/documentos/{becaId}");
        carta.StatusCode.Should().Be(HttpStatusCode.OK);
        carta.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        carta.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        carta.Content.Headers.ContentDisposition.FileName.Should().Contain($"carta-otorgamiento-{becaId:D}.pdf");
        (await carta.Content.ReadAsByteArrayAsync()).AsSpan(0, 4).SequenceEqual("%PDF"u8).Should().BeTrue();

        using var convenio = await reporteria.GetAsync($"/internos/auditoria/documentos/{convenioId}");
        convenio.StatusCode.Should().Be(HttpStatusCode.OK);
        convenio.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        convenio.Content.Headers.ContentDisposition!.FileName.Should().Contain($"convenio-{convenioId:D}.pdf");
        (await convenio.Content.ReadAsByteArrayAsync()).Should().Equal(ApiDePrueba.PdfDePrueba);
    }

    [Fact]
    public async Task DocumentoInexistenteYGuidVacio_404Y400()
    {
        using var reporteria = _api.Cliente("Integracion", con2FA: false, cliente: ApiDePrueba.ClienteAuditoria);

        (await reporteria.GetAsync($"/internos/auditoria/documentos/{Guid.NewGuid()}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await reporteria.GetAsync($"/internos/auditoria/documentos/{Guid.Empty}"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SinAutorizacionValidaOAzpIncorrecto_401Y403()
    {
        var (becaId, _) = await DocumentosAsync();
        using var anonimo = _api.CreateClient();
        using var direccion = _api.Cliente("Direccion");
        using var sinAzp = _api.Cliente("Integracion", con2FA: false);
        using var otroAzp = _api.Cliente("Integracion", con2FA: false, cliente: "otro-cliente");

        (await anonimo.GetAsync($"/internos/auditoria/documentos/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await direccion.GetAsync($"/internos/auditoria/documentos/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sinAzp.GetAsync($"/internos/auditoria/documentos/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await otroAzp.GetAsync($"/internos/auditoria/documentos/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
