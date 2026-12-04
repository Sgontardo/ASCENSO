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
    public async Task Swagger_ListaLosEndpointsDelComiteLaRubricaLaAsignacionYDelEvaluador_ConEsquemaBearer()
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
            "GET /api/evaluacion/programas/{programaId}/evaluaciones/requieren-reasignacion",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica",
            "PUT /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica/ciclo-anterior",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones",
            "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones/postulaciones/{postulacionId}/evaluadores-disponibles",
            "GET /api/evaluacion/mis-evaluaciones",
            "GET /api/evaluacion/mis-evaluaciones/{evaluacionId}",
            "GET /api/evaluacion/mis-evaluaciones/{evaluacionId}/expediente",
            "POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-sin-conflicto",
            "POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-de-conflicto",
            "PUT /api/evaluacion/mis-evaluaciones/{evaluacionId}/borrador",
            "POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/envio",
            "GET /api/evaluacion/mis-evaluaciones/{evaluacionId}/puntuaciones-del-comite",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision",
            "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision/cierre",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking",
            "GET /api/evaluacion/ciclos/{ciclo}/ranking/emitido",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}",
            "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}/resolucion",
            "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/consolidacion",
            "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/emision",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/discrepancia",
            "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/evaluaciones-adicionales",
            "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/confirmacion-puntaje",
            "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera",
            "POST /api/evaluacion/integracion/eventos/cupo-liberado",
            "POST /api/evaluacion/integracion/eventos/oferta-emitida"
        });

        // CA-22.4: no existe una vía alternativa de mutación de evaluaciones Enviadas (sin PUT/PATCH/DELETE de evaluaciones).
        operaciones.Should().NotContain(o => o.Contains("mis-evaluaciones/") && (o.StartsWith("DELETE") || o.StartsWith("PATCH")));
        operaciones.Where(o => o.StartsWith("PUT")).Should().OnlyContain(o =>
            o.EndsWith("/rubrica") || o.EndsWith("/jefatura") || o.EndsWith("/borrador"));
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/emision")
            .GetProperty("post").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "400", "401", "403", "404", "409", "422" });
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}/resolucion")
            .GetProperty("post").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "400", "401", "403", "404", "409", "422" });
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}")
            .GetProperty("get").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "401", "403", "404" });
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision/cierre")
            .GetProperty("post").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "400", "401", "403", "404", "409", "422" });
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera")
            .GetProperty("get").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "401", "403", "404" });
        foreach (var ruta in new[]
                 {
                     "/api/evaluacion/integracion/eventos/cupo-liberado",
                     "/api/evaluacion/integracion/eventos/oferta-emitida"
                 })
        {
            raiz.GetProperty("paths").GetProperty(ruta)
                .GetProperty("post").GetProperty("responses").EnumerateObject().Select(r => r.Name)
                .Should().Contain(new[] { "200", "400", "401", "403", "404", "409" });
        }
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/mis-evaluaciones/{evaluacionId}/puntuaciones-del-comite")
            .GetProperty("get").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "401", "403", "404", "422" });
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/mis-evaluaciones/{evaluacionId}/envio")
            .GetProperty("post").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "400", "401", "403", "404", "409", "422" });
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-de-conflicto")
            .GetProperty("post").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "400", "403", "404", "409", "422" });
        raiz.GetProperty("paths").GetProperty("/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones")
            .GetProperty("post").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "400", "403", "404", "409", "422" });
        var rubrica = raiz.GetProperty("paths").GetProperty("/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica");
        raiz.GetProperty("security").EnumerateArray()
            .SelectMany(r => r.EnumerateObject().Select(p => p.Name)).Should().Contain("Bearer");
        rubrica.GetProperty("put").GetProperty("responses").EnumerateObject().Select(r => r.Name)
            .Should().Contain(new[] { "200", "400", "403", "404", "422" });
        raiz.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer")
            .GetProperty("scheme").GetString().Should().Be("bearer");
    }
}
