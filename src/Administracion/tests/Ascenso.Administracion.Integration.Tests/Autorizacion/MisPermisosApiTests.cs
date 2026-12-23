using System.Net;
using System.Net.Http.Json;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Integration.Tests.Apoyo;

namespace Ascenso.Administracion.Integration.Tests.Autorizacion;

/// <summary>
/// HU-77 (nota de diseño): el portal consulta los permisos de la sesión para ocultar los botones que no puede usar;
/// la protección real sigue siendo la del servidor en cada operación.
/// </summary>
public sealed class MisPermisosApiTests : IClassFixture<ApiDePrueba>
{
    private const string Ruta = "api/identidad/mis-permisos";
    private readonly ApiDePrueba _api;

    public MisPermisosApiTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task MisPermisos_Direccion_RecibeLosPermisosDeSuTipoConAlcanceTotal()
    {
        var mios = await _api.ClienteDe("Direccion").GetFromJsonAsync<MisPermisosDto>(Ruta, ApiJson.Opciones);

        mios!.Tipo.Should().Be(TipoDeUsuario.Direccion);
        mios.Permisos.Should().Contain(new[] { Permisos.GestionarUsuarios, Permisos.GestionarTiposDeUsuario });
        mios.Alcance.Should().Be(TipoDeAlcance.Todos);
        mios.RequiereSegundoFactor.Should().BeTrue();
    }

    [Fact]
    public async Task MisPermisos_Coordinador_NoRecibeLosPermisosDeGestionDeIdentidad()
    {
        var mios = await _api.ClienteDe("Coordinador").GetFromJsonAsync<MisPermisosDto>(Ruta, ApiJson.Opciones);

        mios!.Tipo.Should().Be(TipoDeUsuario.Coordinador);
        mios.Permisos.Should().NotContain(new[] { Permisos.GestionarUsuarios, Permisos.GestionarTiposDeUsuario });
    }

    [Fact]
    public async Task CA_74_1_ElPersonalSinSegundoFactorNoLosRecibe()
    {
        (await _api.ClienteDe("Direccion", conSegundoFactor: false).GetAsync(Ruta))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FA_1_SinSesionSeRechaza()
    {
        (await _api.CreateClient().GetAsync(Ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Obtener_CuentaDeServicio_Responde403()
    {
        (await _api.ClienteDeServicio().GetAsync(Ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("Postulante")]
    [InlineData("Becario")]
    [InlineData("PersonalInterno")]
    public async Task Obtener_UsuarioDelPortal_Responde200(string rol)
    {
        var respuesta = await _api.ClienteDe(rol).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
    }
}
