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
    public void Claims_SubTipoY2FA_SeLeenDelToken()
    {
        var id = Guid.NewGuid();
        var usuario = Usuario(new Claim("sub", id.ToString()), new Claim(ClaimTypes.Role, "Coordinador"), new Claim("2fa", "true"));

        usuario.UsuarioId.Should().Be(id);
        usuario.Rol.Should().Be("Coordinador");
        usuario.Tiene2FA.Should().BeTrue();
    }

    [Fact]
    public void Claims_NameIdentifierSirveComoIdentificador()
    {
        var id = Guid.NewGuid();
        Usuario(new Claim(ClaimTypes.NameIdentifier, id.ToString())).UsuarioId.Should().Be(id);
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
        Usuario(new Claim("2fa", "false"), new Claim("amr", "pwd")).Tiene2FA.Should().BeFalse();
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

    // ── 4.3 Lector simulado de universidades ──────────────────────────────────

    [Fact]
    public async Task Development_RegistraLasUniversidadesSimuladasConDatosSembrados()
    {
        using var api = new ApiDePrueba(_bd);

        var lector = api.Services.GetRequiredService<IUniversidadesElegiblesReader>();

        lector.Should().BeOfType<UniversidadesElegiblesSimuladas>();
        (await lector.ObtenerAsync()).Should().Contain(u => u.UniversidadId == UniversidadesElegiblesSimuladas.UniversidadCatolica);
    }

    [Fact]
    public void Production_NoRegistraElLectorSimulado()
    {
        using var api = new ApiDePrueba(_bd).WithWebHostBuilder(b => b.UseEnvironment("Production"));

        api.Services.GetService<IUniversidadesElegiblesReader>().Should().BeNull();
    }
}
