using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Programas.Configurar;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// GET /internos/programas/{programaId}/responsables (§3.1) y conservación de /responsable singular.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ResponsablesDeProgramaApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ResponsablesDeProgramaApiTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Responsables_DevuelveCoordinadorResuelto_YConservaResponsableSingular()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync();
        using var integracion = _api.Cliente("Integracion", con2FA: false);

        var respuesta = await integracion.GetAsync($"/internos/programas/{programa.Id}/responsables");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        datos.GetProperty("programaId").GetGuid().Should().Be(programa.Id);
        var coordinador = datos.GetProperty("coordinadores").EnumerateArray().Single();
        coordinador.GetProperty("usuarioId").GetGuid().Should().Be(programa.CoordinadorId);
        coordinador.GetProperty("nombre").GetString().Should().NotBeNullOrWhiteSpace();
        coordinador.GetProperty("correo").GetString().Should().NotBeNullOrWhiteSpace();
        datos.GetProperty("direccion").ValueKind.Should().Be(JsonValueKind.Null);

        var singular = await integracion.GetFromJsonAsync<JsonElement>($"/internos/programas/{programa.Id}/responsable");
        singular.GetProperty("coordinadorId").GetGuid().Should().Be(programa.CoordinadorId);
        singular.GetProperty("nombre").GetString().Should().StartWith("Beca Vigente");
    }

    [Fact]
    public async Task Responsables_ProgramaInexistente_404()
    {
        using var integracion = _api.Cliente("Integracion", con2FA: false);

        (await integracion.GetAsync($"/internos/programas/{Guid.NewGuid()}/responsables"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Responsables_SinRolIntegracion_401Y403()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync();
        using var anonimo = _api.CreateClient();
        using var direccion = _api.Cliente("Direccion");

        (await anonimo.GetAsync($"/internos/programas/{programa.Id}/responsables"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await direccion.GetAsync($"/internos/programas/{programa.Id}/responsables"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Responsables_SiAdministracionNoEstaDisponible_503()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync();
        using var fabrica = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IConsultaContactoUsuario>();
            servicios.AddSingleton<IConsultaContactoUsuario>(new ContactoNoDisponible());
        }));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", ApiDePrueba.Token("Integracion", con2FA: false));

        var respuesta = await cliente.GetAsync($"/internos/programas/{programa.Id}/responsables");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await respuesta.Content.ReadAsStringAsync()).Should().NotContain("@");
    }

    private sealed class ContactoNoDisponible : IConsultaContactoUsuario
    {
        public Task<ContactoDeUsuario?> ObtenerAsync(Guid usuarioId, CancellationToken ct = default)
            => Task.FromResult<ContactoDeUsuario?>(null);
    }
}
