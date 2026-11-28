using System.Security.Claims;
using Ascenso.Desembolsos.Api.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public class ConfiguracionDeSeguridadTests
{
    private static IConfiguration Config(bool conKeycloak = true) =>
        new ConfigurationBuilder().AddInMemoryCollection(conKeycloak
            ? new Dictionary<string, string?>
            {
                ["KEYCLOAK_URL"] = "http://keycloak.test",
                ["KEYCLOAK_REALM"] = "ascenso",
                ["KEYCLOAK_AUDIENCIA"] = "desembolsos"
            }
            : new Dictionary<string, string?>()).Build();

    private static IAuthorizationService Autorizacion()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarSeguridad(Config());
        return servicios.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal Usuario(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));

    private static async Task<bool> PermiteBecario(ClaimsPrincipal usuario) =>
        (await Autorizacion().AuthorizeAsync(usuario, ClaimsDeAscenso.PoliticaBecario)).Succeeded;

    [Fact]
    public void Sin_configuracion_de_Keycloak_no_arranca()
    {
        var accion = () => new ServiceCollection().AgregarSeguridad(Config(conKeycloak: false));

        accion.Should().Throw<InvalidOperationException>().WithMessage("*KEYCLOAK_URL*");
    }

    [Fact]
    public async Task Becario_con_rol_y_becarioId_pasa_la_politica() =>
        (await PermiteBecario(Usuario(
            new Claim(ClaimTypes.Role, "Becario"),
            new Claim(ClaimsDeAscenso.BecarioId, Guid.NewGuid().ToString())))).Should().BeTrue();

    [Fact]
    public async Task Rol_Becario_sin_claim_becarioId_no_pasa() =>
        (await PermiteBecario(Usuario(new Claim(ClaimTypes.Role, "Becario")))).Should().BeFalse();

    [Fact]
    public async Task Rol_Becario_con_becarioId_vacio_no_pasa() =>
        (await PermiteBecario(Usuario(
            new Claim(ClaimTypes.Role, "Becario"),
            new Claim(ClaimsDeAscenso.BecarioId, Guid.Empty.ToString())))).Should().BeFalse();

    [Theory]
    [InlineData("Coordinador")]
    [InlineData("MiembroDelComite")]
    public async Task Otros_roles_con_becarioId_no_pasan(string rol) =>
        (await PermiteBecario(Usuario(
            new Claim(ClaimTypes.Role, rol),
            new Claim(ClaimsDeAscenso.BecarioId, Guid.NewGuid().ToString())))).Should().BeFalse();

    [Fact]
    public async Task Usuario_no_autenticado_no_pasa() =>
        (await PermiteBecario(new ClaimsPrincipal(new ClaimsIdentity()))).Should().BeFalse();

    [Fact]
    public void Los_roles_del_realm_de_Keycloak_se_convierten_en_roles()
    {
        var identidad = new ClaimsIdentity(
            new[] { new Claim(ClaimsDeAscenso.RolesDelRealm, "{\"roles\":[\"Becario\",\"otro\"]}") }, "test");

        ConfiguracionDeSeguridad.AgregarRolesDelRealm(identidad);

        new ClaimsPrincipal(identidad).IsInRole("Becario").Should().BeTrue();
    }
}
