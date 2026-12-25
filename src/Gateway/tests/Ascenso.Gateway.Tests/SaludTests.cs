using System.Net;
using System.Text.Json;

namespace Ascenso.Gateway.Tests;

public sealed class SaludTests : IClassFixture<GatewayEscenario>
{
    private readonly GatewayEscenario _escenario;

    public SaludTests(GatewayEscenario escenario)
    {
        _escenario = escenario;
    }

    [Fact]
    public async Task Unidad_Salud_Responde200ConLosOchoClusters()
    {
        // Arrange
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/salud");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
        respuesta.Headers.TryGetValues("X-Correlation-Id", out var correlaciones).Should().BeTrue();
        Guid.TryParse(correlaciones!.Single(), out _).Should().BeTrue();

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        raiz.GetProperty("estado").GetString().Should().Be("Saludable");
        raiz.GetProperty("servicio").GetString().Should().Be("Ascenso.Gateway.Api");
        raiz.GetProperty("clusters")
            .EnumerateArray()
            .Select(elemento => elemento.GetString())
            .Should()
            .Equal(
                "postulaciones",
                "evaluacion",
                "programas",
                "desembolsos",
                "gestion-de-becas",
                "comunicaciones",
                "reporteria",
                "administracion");
    }
}
