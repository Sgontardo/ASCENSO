using System.Net;
using System.Net.Http.Headers;

namespace Ascenso.Gateway.Tests;

public sealed class EnrutamientoTests : IClassFixture<GatewayEscenario>
{
    private readonly GatewayEscenario _escenario;

    public EnrutamientoTests(GatewayEscenario escenario)
    {
        _escenario = escenario;
    }

    [Theory]
    [InlineData("/api/postulaciones/convocatorias", "/convocatorias")]
    [InlineData("/api/evaluacion/evaluaciones", "/api/evaluacion/evaluaciones")]
    [InlineData("/api/programas/programas", "/api/programas/programas")]
    [InlineData("/api/programas", "/api/programas")]
    [InlineData("/api/desembolsos/pagos", "/api/desembolsos/pagos")]
    [InlineData("/api/seguimiento/becas", "/api/seguimiento/becas")]
    [InlineData("/api/comunicaciones/notificaciones", "/api/comunicaciones/notificaciones")]
    [InlineData("/api/reporteria/reportes", "/api/reporteria/reportes")]
    [InlineData("/api/identidad/usuarios", "/api/identidad/usuarios")]
    [InlineData("/api/calendario/periodo-actual", "/api/calendario/periodo-actual")]
    [InlineData("/api/conflictos-de-interes/declaraciones", "/api/conflictos-de-interes/declaraciones")]
    [InlineData("/hubs/notificaciones/negotiate", "/hubs/notificaciones/negotiate")]
    [InlineData("/hubs/consultas/negotiate", "/hubs/consultas/negotiate")]
    [InlineData("/hubs/indicadores/negotiate", "/hubs/indicadores/negotiate")]
    [InlineData("/hubs/notificaciones", "/hubs/notificaciones")]
    [InlineData("/hubs/consultas", "/hubs/consultas")]
    [InlineData("/hubs/indicadores", "/hubs/indicadores")]
    public async Task Unidad_EnrutamientoClusters_ReenviaAlBackendCorrecto(string rutaGateway, string rutaEsperadaBackend)
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, rutaGateway);

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var peticiones = _escenario.Backend.Peticiones;
        peticiones.Should().ContainSingle();
        peticiones[0].Metodo.Should().Be("GET");
        peticiones[0].Ruta.Should().Be(rutaEsperadaBackend);
    }

    [Fact]
    public async Task Unidad_PostulacionesConvocatorias_EliminaPrefijoYConservaConsulta()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/postulaciones/convocatorias?estado=Abierta");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var capturada = _escenario.Backend.UltimaPeticion;
        capturada.Ruta.Should().Be("/convocatorias");
        capturada.Consulta.Should().Be("?estado=Abierta");
    }

    [Fact]
    public async Task Unidad_HubSignalRNegotiatePost_ReenviaAlBackend()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Post, "/hubs/notificaciones/negotiate");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        _escenario.Backend.UltimaPeticion.Metodo.Should().Be("POST");
        _escenario.Backend.UltimaPeticion.Ruta.Should().Be("/hubs/notificaciones/negotiate");
    }

    [Fact]
    public async Task Unidad_AuthorizationBearer_SePreservaIntacta()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/evaluacion/evaluaciones");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "token-sintetico-de-prueba");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        _escenario.Backend.UltimaPeticion.Authorization.Should().Be("Bearer token-sintetico-de-prueba");
    }

    [Fact]
    public async Task Unidad_PostulacionesBusquedaPublicaHu79_EliminaPrefijoYPreservaAuthorization()
    {
        // Arrange
        _escenario.Backend.Reiniciar();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/postulaciones/postulantes/buscar?termino=V-123");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "token-hu79");

        // Act
        using var respuesta = await _escenario.Cliente.SendAsync(peticion);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var capturada = _escenario.Backend.UltimaPeticion;
        capturada.Ruta.Should().Be("/postulantes/buscar");
        capturada.Consulta.Should().Be("?termino=V-123");
        capturada.Authorization.Should().Be("Bearer token-hu79");
    }
}
