using System.Text.Json;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class SwaggerTests : IDisposable
{
    private readonly ApiDePrueba _api;

    public SwaggerTests(BaseDeDatosFixture bd) => _api = new ApiDePrueba(bd);

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Swagger_ListaLosSeisEndpointsDelComite_ConEsquemaBearer()
    {
        var json = await _api.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;

        var operaciones = raiz.GetProperty("paths").EnumerateObject()
            .SelectMany(ruta => ruta.Value.EnumerateObject().Select(op => $"{op.Name.ToUpperInvariant()} {ruta.Name}"))
            .ToList();

        operaciones.Should().BeEquivalentTo(new[]
        {
            "GET /api/evaluacion/programas/{programaId}/comite",
            "GET /api/evaluacion/programas/{programaId}/comite/candidatos",
            "POST /api/evaluacion/programas/{programaId}/comite/miembros",
            "POST /api/evaluacion/programas/{programaId}/comite/miembros/{usuarioId}/desactivacion",
            "PUT /api/evaluacion/programas/{programaId}/comite/jefatura",
            "GET /api/evaluacion/programas/{programaId}/evaluaciones/requieren-reasignacion"
        });
        raiz.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer")
            .GetProperty("scheme").GetString().Should().Be("bearer");
    }
}
