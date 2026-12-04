using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Integration.Tests.Apoyo;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// Cambio técnico, tarea 6.1 (spec "Rutas bajo el prefijo del servicio"): todas las rutas de negocio están bajo
/// /api/programas; las rutas anteriores de donantes y aportes ya no existen.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiRutasDelServicioTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiRutasDelServicioTests(ApiDePrueba api) => _api = api;

    private static object Donante() => new
    {
        Nombre = "Donante de rutas",
        Tipo = 1,
        Identificacion = ApiDePrueba.IdentificacionNueva(),
        Contacto = new { Persona = "Ana Pérez", Correo = "ana@empresa.com", Telefono = "0212-5551234" }
    };

    [Fact]
    public async Task Donantes_BajoElPrefijo_201()
    {
        (await _api.Cliente("AdministradorFinanciero").PostAsJsonAsync("/api/programas/donantes", Donante()))
            .StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Aportes_BajoElPrefijo_200()
    {
        (await _api.Cliente("AdministradorFinanciero").GetAsync($"/api/programas/aportes?programaId={Guid.NewGuid()}"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("POST", "/api/donantes")]
    [InlineData("GET", "/api/aportes?programaId=00000000-0000-0000-0000-000000000001")]
    public async Task RutasAnteriores_404(string metodo, string ruta)
    {
        var cliente = _api.Cliente("AdministradorFinanciero");

        var r = metodo == "POST" ? await cliente.PostAsJsonAsync(ruta, Donante()) : await cliente.GetAsync(ruta);

        r.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OpenApi_TodasLasRutasDeNegocioEstanBajoElPrefijo()
    {
        var documento = await _api.CreateClient().GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");

        var fueraDelPrefijo = documento.GetProperty("paths").EnumerateObject()
            .Select(p => p.Name)
            .Where(r => r != "/api/programas" && !r.StartsWith("/api/programas/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        fueraDelPrefijo.Should().BeEmpty("el gateway enruta por prefijo: /api/programas → servicio de Programas");
    }
}
