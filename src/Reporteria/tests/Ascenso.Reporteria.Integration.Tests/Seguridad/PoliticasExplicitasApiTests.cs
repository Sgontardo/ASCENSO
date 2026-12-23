using System.Net;
using System.Net.Http.Json;
using Ascenso.Reporteria.Integration.Tests.Apoyo;

namespace Ascenso.Reporteria.Integration.Tests.Seguridad;

/// <summary>
/// RF-33 / HU-67 (Auditoría al 100 %, §3.2): el consentimiento de presentación solo lo ve o lo decide un usuario con
/// rol Becario. Sin token, 401; con una cuenta de servicio o un postulante sin beca, 403. La titularidad la sigue
/// comprobando el caso de uso (<c>ConsentimientoDePresentacionTests.NadieMasQueElBecarioPuedeVerODecidir</c>).
/// </summary>
public sealed class PoliticasExplicitasApiTests : IClassFixture<ApiDePrueba>
{
    private static readonly Guid Beca = Guid.NewGuid();

    private readonly ApiDePrueba _api;

    public PoliticasExplicitasApiTests(ApiDePrueba api) => _api = api;

    public static TheoryData<string, string> EndpointsDelConsentimiento() => new()
    {
        { "GET", "api/reporteria/mis-becas/privacidad" },
        { "GET", $"api/reporteria/becas/{Beca}/consentimiento" },
        { "POST", $"api/reporteria/becas/{Beca}/consentimiento/otorgamiento" },
        { "POST", $"api/reporteria/becas/{Beca}/consentimiento/retiro" }
    };

    [Theory]
    [MemberData(nameof(EndpointsDelConsentimiento))]
    public async Task EndpointDelConsentimiento_SinToken_Responde401(string metodo, string ruta)
    {
        var respuesta = await _api.CreateClient().SendAsync(Solicitud(metodo, ruta));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(EndpointsDelConsentimiento))]
    public async Task EndpointDelConsentimiento_CuentaDeServicio_Responde403(string metodo, string ruta)
    {
        var respuesta = await _api.ClienteDeServicio().SendAsync(Solicitud(metodo, ruta));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [MemberData(nameof(EndpointsDelConsentimiento))]
    public async Task EndpointDelConsentimiento_PostulanteSinBeca_Responde403(string metodo, string ruta)
    {
        var respuesta = await _api.ClienteDe("Postulante", Guid.NewGuid()).SendAsync(Solicitud(metodo, ruta));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task MisBecas_Becario_Responde200()
    {
        var respuesta = await _api.ClienteDe("Becario", Guid.NewGuid()).GetAsync("api/reporteria/mis-becas/privacidad");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
    }

    private static HttpRequestMessage Solicitud(string metodo, string ruta) =>
        new(new HttpMethod(metodo), ruta)
        {
            Content = metodo == "POST" ? JsonContent.Create(new { datos = new[] { "Nombre" } }) : null
        };
}
