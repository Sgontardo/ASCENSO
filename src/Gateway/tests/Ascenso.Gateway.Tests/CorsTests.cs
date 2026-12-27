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

    [Fact]
    public async Task Unidad_RespuestaBackendConCorsPropio_NoDuplicaCabecerasCors()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        _escenario.Backend.ConfigurarRespuesta = resp =>
        {
            resp.Headers["Access-Control-Allow-Origin"] = "http://localhost:3000";
            resp.Headers["Access-Control-Allow-Credentials"] = "true";
        };
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/comunicaciones/notificaciones");
        peticion.Headers.Add("Origin", "http://localhost:3000");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.IsSuccessStatusCode.Should().BeTrue();
        respuesta.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle()
            .Which.Should().Be("http://localhost:3000");
        respuesta.Headers.GetValues("Access-Control-Allow-Credentials").Should().ContainSingle()
            .Which.Should().Be("true");
    }

    [Fact]
    public async Task Unidad_RespuestaDescargaConOrigenPermitido_ExponeContentDispositionYCorrelacion()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        _escenario.Backend.ConfigurarRespuesta = resp =>
        {
            resp.Headers["Content-Disposition"] = "attachment; filename=\"reporte.pdf\"";
        };
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/reporteria/reportes");
        peticion.Headers.Add("Origin", "http://localhost:3000");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.IsSuccessStatusCode.Should().BeTrue();
        var expuestas = string.Join(",", respuesta.Headers.GetValues("Access-Control-Expose-Headers")).ToLowerInvariant();
        expuestas.Should().Contain("content-disposition");
        expuestas.Should().Contain("x-correlation-id");
    }

    [Fact]
    public async Task Unidad_RespuestaBackendConCorsYOrigenNoPermitido_EliminaCabeceraCorsUpstream()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        _escenario.Backend.ConfigurarRespuesta = resp =>
        {
            resp.Headers["Access-Control-Allow-Origin"] = "https://evil.example";
        };
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/evaluacion/evaluaciones");
        peticion.Headers.Add("Origin", "https://evil.example");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.IsSuccessStatusCode.Should().BeTrue();
        respuesta.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }
}
