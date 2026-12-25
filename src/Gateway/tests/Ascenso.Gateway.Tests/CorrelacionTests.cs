using System.Net;

namespace Ascenso.Gateway.Tests;

public sealed class CorrelacionTests : IClassFixture<GatewayEscenario>
{
    private readonly GatewayEscenario _escenario;

    public CorrelacionTests(GatewayEscenario escenario)
    {
        _escenario = escenario;
    }

    [Fact]
    public async Task Unidad_CorrelacionIdAusente_GeneraYPropagaEnRequestYResponse()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/evaluacion/evaluaciones");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var generado = respuesta.Headers.GetValues("X-Correlation-Id").Single();
        Guid.TryParse(generado, out _).Should().BeTrue();
        _escenario.Backend.UltimaPeticion.CorrelacionId.Should().Be(generado);
    }

    [Fact]
    public async Task Unidad_CorrelacionIdEntrante_ConservaEnRequestYResponse()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/evaluacion/evaluaciones");
        peticion.Headers.Add("X-Correlation-Id", "correlacion-prueba-001");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Headers.GetValues("X-Correlation-Id").Single().Should().Be("correlacion-prueba-001");
        _escenario.Backend.UltimaPeticion.CorrelacionId.Should().Be("correlacion-prueba-001");
    }
}
