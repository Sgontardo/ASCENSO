using System.Net;
using Ascenso.Reporteria.Integration.Tests.Apoyo;

namespace Ascenso.Reporteria.Integration.Tests.Seguridad;

/// <summary>HU-74 (CA-74.1): una pantalla de la Dirección sin segundo factor lleva a la verificación.</summary>
public sealed class SesionConDosPasosTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public SesionConDosPasosTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task DireccionSinSegundoFactor_Recibe401ConElIndicadorDeVerificacion()
    {
        var respuesta = await _api.ClienteDe("Direccion", Guid.NewGuid(), conSegundoFactor: false).GetAsync("api/reporteria/bitacora");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        respuesta.Headers.WwwAuthenticate.ToString().Should().Contain("insufficient_user_authentication");
    }
}
