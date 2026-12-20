using System.Security.Claims;
using Ascenso.Desembolsos.Api.Seguridad;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public class UsuarioActualTests
{
    private static readonly Guid Sujeto = Guid.NewGuid();
    private static readonly Guid Becario = Guid.NewGuid();

    private static UsuarioActual Crear(ClaimsPrincipal? usuario)
    {
        var accesor = Substitute.For<IHttpContextAccessor>();
        accesor.HttpContext.Returns(usuario is null ? (HttpContext?)null : new DefaultHttpContext { User = usuario });
        return new UsuarioActual(accesor);
    }

    private static ClaimsPrincipal Autenticado(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));

    [Fact]
    public void Becario_con_todos_los_claims_expone_su_identidad()
    {
        var u = Crear(Autenticado(
            new Claim(ClaimsDeAscenso.Sujeto, Sujeto.ToString()),
            new Claim(ClaimTypes.Role, ClaimsDeAscenso.RolBecario),
            new Claim(ClaimsDeAscenso.BecarioId, Becario.ToString()),
            new Claim(ClaimsDeAscenso.Identificacion, "V-12345678"),
            new Claim(ClaimsDeAscenso.MetodosDeAutenticacion, ClaimsDeAscenso.SegundoFactor)));

        u.UsuarioId.Valor.Should().Be(Sujeto);
        u.Rol.Should().Be("Becario");
        u.BecarioId!.Value.Valor.Should().Be(Becario);
        u.Identificacion.Should().Be("V-12345678");
        u.Tiene2FA.Should().BeTrue();
    }

    [Fact]
    public void Sin_segundo_factor_Tiene2FA_es_falso()
    {
        var u = Crear(Autenticado(new Claim(ClaimsDeAscenso.Sujeto, Sujeto.ToString())));

        u.Tiene2FA.Should().BeFalse();
    }

    [Fact]
    public void Sin_usuario_no_lanza_y_no_tiene_becario()
    {
        foreach (var u in new[] { Crear(null), Crear(new ClaimsPrincipal(new ClaimsIdentity())) })
        {
            u.BecarioId.Should().BeNull();
            u.UsuarioId.Valor.Should().Be(Guid.Empty);
            u.Rol.Should().Be("Anonimo");
            u.Identificacion.Should().BeEmpty();
        }
    }

    [Theory]
    [InlineData("no-es-un-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Claim_becarioId_invalido_se_trata_como_ausente(string valor)
    {
        var u = Crear(Autenticado(new Claim(ClaimsDeAscenso.BecarioId, valor)));

        u.BecarioId.Should().BeNull();
    }

    [Fact]
    public void Coordinador_conserva_su_rol_y_no_tiene_BecarioId()
    {
        var u = Crear(Autenticado(
            new Claim(ClaimsDeAscenso.Sujeto, Sujeto.ToString()),
            new Claim(ClaimTypes.Role, "Coordinador")));

        u.Rol.Should().Be("Coordinador");
        u.BecarioId.Should().BeNull();
    }

    [Theory]
    [InlineData("AdministradorFinanciero")]
    [InlineData("Direccion")]
    [InlineData("Coordinador")]
    [InlineData("Integracion")]
    public void Roles_de_negocio_con_roles_auxiliares_previos_conservan_su_rol(string rolDeNegocio)
    {
        var u = Crear(Autenticado(
            new Claim(ClaimsDeAscenso.Sujeto, Sujeto.ToString()),
            new Claim(ClaimTypes.Role, "default-roles-ascenso"),
            new Claim(ClaimTypes.Role, "offline_access"),
            new Claim(ClaimTypes.Role, rolDeNegocio)));

        u.Rol.Should().Be(rolDeNegocio);
    }
}
