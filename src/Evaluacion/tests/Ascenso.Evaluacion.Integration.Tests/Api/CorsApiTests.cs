using System.Net;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// CORS del Flujo 1 (HU-14 a HU-16): el frontend local (http://localhost:3000) consume directamente
/// Ascenso.Evaluacion.Api en desarrollo, por lo que el preflight y las respuestas deben autorizar ese
/// origen con las cabeceras del portal y rechazar los no listados.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class CorsApiTests : IDisposable
{
    private const string OrigenPermitido = "http://localhost:3000";
    private const string OrigenNoListado = "http://origen-no-autorizado.local";

    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();

    public CorsApiTests(BaseDeDatosFixture bd) => _api = new ApiDePrueba(bd);

    public void Dispose() => _api.Dispose();

    private string RutaComite => $"/api/evaluacion/programas/{_programa.Valor}/comite";

    private static StringValuesDeCabecera Valores(HttpResponseMessage respuesta, string cabecera) =>
        new(respuesta.Headers.TryGetValues(cabecera, out var valores) ? valores.ToArray() : Array.Empty<string>());

    [Fact]
    public async Task Preflight_DesdeOrigenPermitido_AutorizaElOrigenYLasCabecerasDelPortal()
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Options, RutaComite);
        solicitud.Headers.Add("Origin", OrigenPermitido);
        solicitud.Headers.Add("Access-Control-Request-Method", "GET");
        solicitud.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,x-correlation-id");

        var respuesta = await _api.CreateClient().SendAsync(solicitud);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Valores(respuesta, "Access-Control-Allow-Origin").Separados.Should().ContainSingle()
            .Which.Should().Be(OrigenPermitido);

        var cabecerasPermitidas = Valores(respuesta, "Access-Control-Allow-Headers").Separados;
        cabecerasPermitidas.Should().Contain(new[] { "authorization", "content-type", "x-correlation-id" });
    }

    [Fact]
    public async Task Get_DesdeOrigenPermitido_ExponeElCorrelationId()
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Add("Origin", OrigenPermitido);

        var respuesta = await cliente.GetAsync(RutaComite);

        Valores(respuesta, "Access-Control-Allow-Origin").Separados.Should().ContainSingle()
            .Which.Should().Be(OrigenPermitido);
        Valores(respuesta, "Access-Control-Expose-Headers").Separados.Should().Contain("x-correlation-id");
    }

    [Fact]
    public async Task Preflight_DesdeOrigenNoListado_NoEmiteAccessControlAllowOrigin()
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Options, RutaComite);
        solicitud.Headers.Add("Origin", OrigenNoListado);
        solicitud.Headers.Add("Access-Control-Request-Method", "GET");

        var respuesta = await _api.CreateClient().SendAsync(solicitud);

        Valores(respuesta, "Access-Control-Allow-Origin").Separados.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_DesdeOrigenNoListado_NoEmiteAccessControlAllowOrigin()
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Add("Origin", OrigenNoListado);

        var respuesta = await cliente.GetAsync(RutaComite);

        Valores(respuesta, "Access-Control-Allow-Origin").Separados.Should().BeEmpty();
    }

    /// <summary>Cabeceras de respuesta normalizadas a minúsculas y separadas por coma.</summary>
    private readonly record struct StringValuesDeCabecera(string[] Valores)
    {
        public string[] Separados => Valores
            .SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(v => v.ToLowerInvariant())
            .ToArray();
    }
}
