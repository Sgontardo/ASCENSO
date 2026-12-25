namespace Ascenso.Gateway.Tests;

public sealed class CorsTests : IClassFixture<GatewayEscenario>
{
    private readonly GatewayEscenario _escenario;

    public CorsTests(GatewayEscenario escenario)
    {
        _escenario = escenario;
    }

    [Fact]
    public async Task Unidad_PreflightCorsSignalR_PermiteCredencialesYCabeceras()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Options, "/hubs/notificaciones/negotiate");
        peticion.Headers.Add("Origin", "http://localhost:3000");
        peticion.Headers.Add("Access-Control-Request-Method", "POST");
        peticion.Headers.Add("Access-Control-Request-Headers", "X-SignalR-User-Agent,Authorization");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.IsSuccessStatusCode.Should().BeTrue();
        respuesta.Headers.GetValues("Access-Control-Allow-Origin").Single().Should().Be("http://localhost:3000");
        respuesta.Headers.GetValues("Access-Control-Allow-Credentials").Single().Should().Be("true");
        var cabecerasPermitidas = string.Join(",", respuesta.Headers.GetValues("Access-Control-Allow-Headers")).ToLowerInvariant();
        cabecerasPermitidas.Should().Contain("x-signalr-user-agent");
        cabecerasPermitidas.Should().Contain("authorization");
        _escenario.Backend.Peticiones.Should().BeEmpty();
    }
}
