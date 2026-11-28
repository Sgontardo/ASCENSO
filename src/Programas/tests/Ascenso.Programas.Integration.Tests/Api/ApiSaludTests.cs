using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Integration.Tests.Apoyo;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// Cambio técnico, tarea 9.1 (spec "Salud del servicio"): GET /salud responde 200 sin token, para el compose y el
/// gateway. Cualquier otra ruta sin [Authorize] explícito también exige token (política por defecto).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiSaludTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiSaludTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Salud_SinToken_200()
    {
        var r = await _api.CreateClient().GetAsync("/salud");

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("servicio").GetString().Should().Be("Ascenso.Programas");
    }
}
