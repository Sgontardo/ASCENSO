using System.Net;
using System.Text.Json;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class SwaggerTests : IDisposable
{
    private readonly ApiDePrueba _api;

    public SwaggerTests(PostgresFixture pg) => _api = new ApiDePrueba(pg);

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Swagger_lista_todos_los_endpoints_con_su_esquema_Bearer()
    {
        var respuesta = await _api.CreateClient().GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = doc.RootElement;

        var rutas = raiz.GetProperty("paths");
        rutas.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(new[]
        {
            "/api/desembolsos/reportes/financiero",
            "/api/desembolsos/reportes/financiero/{id}",
            "/api/desembolsos/reportes/financiero/{id}/archivo",
            "/api/desembolsos/mi-beca/datos-de-pago",
            "/api/desembolsos/mi-beca/datos-de-pago/modificacion/solicitud",
            "/api/desembolsos/mi-beca/datos-de-pago/modificacion/confirmacion",
            "/api/desembolsos/mi-beca/datos-de-pago/historial",
            "/api/desembolsos/mi-beca/desembolsos",
            "/api/desembolsos/becarios/{becarioId}/datos-de-pago/modificacion/solicitud",
            "/api/desembolsos/becarios/{becarioId}/datos-de-pago/modificacion/confirmacion",
            "/api/desembolsos/becarios/{becarioId}/datos-de-pago/historial",
            "/api/desembolsos/becas-por-programar",
            "/api/desembolsos/becas/{becaId}/calendario/propuesta",
            "/api/desembolsos/becas/{becaId}/calendario",
            "/api/desembolsos/becas/{becaId}/calendario/desembolsos",
            "/api/desembolsos/programados",
            "/api/desembolsos/por-resolver",
            "/api/desembolsos/alertas/revision-de-suspension",
            "/api/desembolsos/{desembolsoId}/confirmacion/solicitud",
            "/api/desembolsos/{desembolsoId}/confirmacion",
            "/api/desembolsos/{desembolsoId}/falla",
            "/api/desembolsos/{desembolsoId}/devolucion",
            "/api/desembolsos/{desembolsoId}/reprogramacion"
        });

        var baseMiBeca = rutas.GetProperty("/api/desembolsos/mi-beca/datos-de-pago");
        baseMiBeca.TryGetProperty("post", out _).Should().BeTrue();
        baseMiBeca.TryGetProperty("get", out _).Should().BeTrue();

        rutas.GetProperty("/api/desembolsos/mi-beca/datos-de-pago/modificacion/solicitud")
            .TryGetProperty("post", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/mi-beca/datos-de-pago/modificacion/confirmacion")
            .TryGetProperty("post", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/mi-beca/datos-de-pago/historial")
            .TryGetProperty("get", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/mi-beca/desembolsos")
            .GetProperty("get").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();
        rutas.GetProperty("/api/desembolsos/becarios/{becarioId}/datos-de-pago/modificacion/solicitud")
            .TryGetProperty("post", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/becarios/{becarioId}/datos-de-pago/modificacion/confirmacion")
            .TryGetProperty("post", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/becarios/{becarioId}/datos-de-pago/historial")
            .TryGetProperty("get", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/becas-por-programar")
            .TryGetProperty("get", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/becas/{becaId}/calendario/propuesta")
            .TryGetProperty("post", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/becas/{becaId}/calendario")
            .TryGetProperty("post", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/becas/{becaId}/calendario/desembolsos")
            .TryGetProperty("post", out _).Should().BeTrue();
        rutas.GetProperty("/api/desembolsos/programados")
            .GetProperty("get").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();
        rutas.GetProperty("/api/desembolsos/{desembolsoId}/confirmacion/solicitud")
            .GetProperty("post").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();
        rutas.GetProperty("/api/desembolsos/{desembolsoId}/confirmacion")
            .GetProperty("post").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();
        rutas.GetProperty("/api/desembolsos/por-resolver")
            .GetProperty("get").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();
        rutas.GetProperty("/api/desembolsos/{desembolsoId}/falla")
            .GetProperty("post").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();
        rutas.GetProperty("/api/desembolsos/{desembolsoId}/devolucion")
            .GetProperty("post").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();
        rutas.GetProperty("/api/desembolsos/{desembolsoId}/reprogramacion")
            .GetProperty("post").GetProperty("summary").GetString().Should().NotBeNullOrWhiteSpace();

        var bearer = raiz.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        bearer.GetProperty("type").GetString().Should().Be("http");
        bearer.GetProperty("scheme").GetString().Should().Be("bearer");
        bearer.GetProperty("bearerFormat").GetString().Should().Be("JWT");

        raiz.GetProperty("security").GetArrayLength().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task La_interfaz_de_Swagger_esta_disponible_en_Development()
    {
        var respuesta = await _api.CreateClient().GetAsync("/swagger/index.html");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
