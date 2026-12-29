using Ascenso.Programas.Integration.Tests.Apoyo;
using System.Security.Claims;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Infrastructure.Adapters;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// HU-27 tareas 4.3 y 5.1: lector simulado solo fuera de Production e IUsuarioActual leído de los claims del JWT.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class SeguridadYEntornoTests
{
    private readonly BaseDeDatosFixture _bd;

    public SeguridadYEntornoTests(BaseDeDatosFixture bd) => _bd = bd;

    // ── 5.1 UsuarioActualDesdeClaims ──────────────────────────────────────────

    private static UsuarioActualDesdeClaims Usuario(params Claim[] claims)
    {
        var contexto = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Prueba")) };
        return new UsuarioActualDesdeClaims(new HttpContextAccessor { HttpContext = contexto });
    }

    [Fact]
    public void Claims_SubTipoY2FA_SeLeenDelTokenDeKeycloak()
    {
        var id = Guid.NewGuid();
        var usuario = Usuario(new Claim("sub", id.ToString()), new Claim(ClaimTypes.Role, "Coordinador"),
            new Claim("amr", "pwd"), new Claim("amr", "otp"));

        usuario.UsuarioId.Should().Be(id);
        usuario.Rol.Should().Be("Coordinador");
        usuario.Tiene2FA.Should().BeTrue();
    }

    [Fact]
    public void Claims_ElTipoDeUsuarioEsElRolDelAreaEntreLosRolesDelRealm()
    {
        // Keycloak también envía roles por defecto (default-roles-ascenso, offline_access…)
        Usuario(new Claim(ClaimTypes.Role, "default-roles-ascenso"), new Claim(ClaimTypes.Role, "offline_access"),
                new Claim(ClaimTypes.Role, "AdministradorFinanciero"))
            .Rol.Should().Be("AdministradorFinanciero");
    }

    [Fact]
    public void Claims_SoloSubIdentificaAlUsuario_YElClaim2faNoReemplazaAAmr()
    {
        // Cambio técnico (design decisión 4): sin TestAuthHandler, solo valen los claims que emite Keycloak.
        var usuario = Usuario(new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim("2fa", "true"));

        usuario.UsuarioId.Should().Be(Guid.Empty);
        usuario.Tiene2FA.Should().BeFalse();
    }

    [Fact]
    public void Claims_AmrConOtp_EquivaleA2FA()
    {
        // Keycloak informa el segundo factor en el claim amr
        Usuario(new Claim("amr", "pwd"), new Claim("amr", "otp")).Tiene2FA.Should().BeTrue();
    }

    [Fact]
    public void Claims_SinSegundoFactor_NoTiene2FA()
    {
        Usuario(new Claim("amr", "pwd")).Tiene2FA.Should().BeFalse();
    }

    [Fact]
    public void Claims_SinUsuarioAutenticado_NoTieneIdentidadNiTipo()
    {
        var usuario = Usuario();

        usuario.UsuarioId.Should().Be(Guid.Empty);
        usuario.Rol.Should().BeEmpty();
        usuario.Tiene2FA.Should().BeFalse();
    }

    [Fact]
    public void Api_RegistraUsuarioActualDesdeClaims()
    {
        using var api = new ApiDePrueba(_bd);
        using var scope = api.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IUsuarioActual>().Should().BeOfType<UsuarioActualDesdeClaims>();
    }

    // ── HU-30: adaptadores simulados solo en desarrollo (D-A2-08) ──────────────

    [Fact]
    public void Development_UsaElAlmacenLocalYElOtpSimulados_YUniversidadesReales()
    {
        using var api = new ApiDePrueba(_bd);
        using var scope = api.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<Ascenso.Programas.Application.Universidades.IAlmacenDeDocumentos>()
            .Should().BeOfType<Ascenso.Programas.Infrastructure.Adapters.AlmacenLocalSimulado>();
        scope.ServiceProvider.GetRequiredService<Ascenso.Programas.Application.Universidades.IServicioOtp>()
            .Should().BeOfType<Ascenso.Programas.Infrastructure.Adapters.ServicioOtpSimulado>();
        scope.ServiceProvider.GetRequiredService<IUniversidadesElegiblesReader>()
            .Should().BeOfType<Ascenso.Programas.Infrastructure.Persistence.Repositories.UniversidadesAliadasReader>();
    }

    [Fact]
    public void Development_ConAdministracion_UsaOtpDeIdentidadSinSimulador()
    {
        using var api = new ApiDePrueba(_bd).WithWebHostBuilder(b =>
            b.UseSetting("AREA7_ADMINISTRACION_URL", "https://administracion.test"));
        using var scope = api.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<Ascenso.Programas.Application.Universidades.IServicioOtp>()
            .Should().BeOfType<Ascenso.Programas.Infrastructure.Adapters.ServicioOtpIdentidad>();
        scope.ServiceProvider.GetService<Ascenso.Programas.Infrastructure.Adapters.ServicioOtpSimulado>().Should().BeNull();
    }

    [Fact]
    public void Production_SinFirebaseNiOtpReal_NoArranca()
    {
        using var api = new ApiDePrueba(_bd).WithWebHostBuilder(b => b.UseEnvironment("Production"));

        var arrancar = () => api.Services;

        arrancar.Should().Throw<InvalidOperationException>().WithMessage("*FIREBASE_STORAGE_BUCKET*");
    }
}
