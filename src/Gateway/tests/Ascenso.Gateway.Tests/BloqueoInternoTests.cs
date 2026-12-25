using System.Net;

namespace Ascenso.Gateway.Tests;

public sealed class BloqueoInternoTests : IClassFixture<GatewayEscenario>
{
    private readonly GatewayEscenario _escenario;

    public BloqueoInternoTests(GatewayEscenario escenario)
    {
        _escenario = escenario;
    }

    [Theory]
    [InlineData("/internos/eventos")]
    [InlineData("/internos")]
    [InlineData("/internos/")]
    [InlineData("/INTERNOS/Eventos")]
    [InlineData("/integracion/eventos")]
    [InlineData("/integracion")]
    [InlineData("/INTEGRACION/Eventos")]
    [InlineData("/api/postulaciones/internos/postulantes/buscar")]
    [InlineData("/api/postulaciones/internos")]
    [InlineData("/api/postulaciones/internos/")]
    [InlineData("/API/POSTULACIONES/INTERNOS/Postulantes/Buscar")]
    [InlineData("/api/postulaciones/integracion/eventos")]
    [InlineData("/api/postulaciones/integracion")]
    [InlineData("/api/identidad/otp/emitir")]
    [InlineData("/api/identidad/otp")]
    [InlineData("/api/identidad/otp/")]
    [InlineData("/API/IDENTIDAD/OTP/Emitir")]
    public async Task Unidad_BloqueoSuperficieInterna_Responde404SinReenviar(string ruta)
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, ruta);

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        respuesta.Headers.TryGetValues("X-Correlation-Id", out _).Should().BeTrue();
        _escenario.Backend.Peticiones.Should().BeEmpty();
    }

    [Theory]
    [InlineData("POST", "/internos/eventos")]
    [InlineData("POST", "/integracion/eventos")]
    [InlineData("GET", "/api/postulaciones/internos/postulantes/buscar")]
    [InlineData("POST", "/api/identidad/otp/emitir")]
    public async Task Unidad_BloqueoSolicitudPorMetodo_Responde404SinReenviar(string metodo, string ruta)
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = metodo == "POST" ? new StringContent("{}") : null
        };

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        _escenario.Backend.Peticiones.Should().BeEmpty();
    }
}
