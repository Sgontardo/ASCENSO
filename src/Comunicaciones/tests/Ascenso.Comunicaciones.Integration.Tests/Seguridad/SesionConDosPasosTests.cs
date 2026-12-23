using System.Net;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;

namespace Ascenso.Comunicaciones.Integration.Tests.Seguridad;

/// <summary>HU-74 (CA-74.1, CA-74.4): el personal sin segundo factor no opera; postulantes y becarios no lo necesitan.</summary>
public sealed class SesionConDosPasosTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public SesionConDosPasosTests(ApiDePrueba api) => _api = api;

    [Theory]
    [InlineData("Coordinador", false, HttpStatusCode.Unauthorized)]
    [InlineData("AdministradorFinanciero", false, HttpStatusCode.Unauthorized)]
    [InlineData("Coordinador", true, HttpStatusCode.OK)]
    [InlineData("Postulante", false, HttpStatusCode.OK)]
    public async Task MisNotificaciones_SesionDelPersonalSinSegundoFactor_SeRechaza(string rol, bool conSegundoFactor, HttpStatusCode esperado)
    {
        var respuesta = await _api.ClienteDe(rol, conSegundoFactor).GetAsync("api/comunicaciones/notificaciones");

        respuesta.StatusCode.Should().Be(esperado);
        if (esperado == HttpStatusCode.Unauthorized)
            respuesta.Headers.WwwAuthenticate.ToString().Should().Contain("insufficient_user_authentication");
    }
}
