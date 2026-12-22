using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Reporteria.Integration.Tests.Apoyo;

namespace Ascenso.Reporteria.Integration.Tests.Seguridad;

/// <summary>
/// RF-37 / HU-70 / HU-71: <c>POST /internos/eventos</c> de Reportería exige <c>PoliticaServicioInterno</c>
/// (rol Integracion o ServicioInterno, audiencia reporteria-api y sin amr=otp).
/// </summary>
public sealed class EventosInternosSeguridadApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public EventosInternosSeguridadApiTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task EventosInternos_SinJwt_Responde401()
    {
        var respuesta = await _api.CreateClient().PostAsJsonAsync("internos/eventos", Sobre());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EventosInternos_AudienciaInvalida_Responde401()
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Integracion" }, Guid.NewGuid(), conSegundoFactor: false, audiencia: "otra-api"));

        var respuesta = await cliente.PostAsJsonAsync("internos/eventos", Sobre());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EventosInternos_RolHumano_Responde403()
    {
        var respuesta = await _api.ClienteDe("Coordinador", Guid.NewGuid()).PostAsJsonAsync("internos/eventos", Sobre());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task EventosInternos_RolIntegracionSinOtp_Responde200()
    {
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", Sobre());

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
    }

    private static object Sobre() => new
    {
        eventoId = Guid.NewGuid(),
        tipo = "EventoDeSeguridad",
        origen = "Ascenso.Pruebas",
        ocurridoEn = DateTimeOffset.UtcNow,
        correlacion = "seguridad",
        contenido = new { valor = 1 }
    };
}
