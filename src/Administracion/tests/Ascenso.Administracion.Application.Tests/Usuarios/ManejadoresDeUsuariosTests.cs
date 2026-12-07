using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Usuarios;

public class ManejadoresDeUsuariosTests
{
    private readonly IUsuariosRepository _usuarios = Substitute.For<IUsuariosRepository>();
    private readonly IProveedorDeIdentidad _identidad = Substitute.For<IProveedorDeIdentidad>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly ManejadoresDeUsuarios _manejadores;

    public ManejadoresDeUsuariosTests()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);
        var tipos = Substitute.For<ICatalogoDeTipos>();
        tipos.ObtenerParaAsignarAsync(default!).ReturnsForAnyArgs(c => TipoDeUsuario.Base.FirstOrDefault(t => t.Codigo == c.Arg<string>()));
        tipos.ObtenerVigenteAsync(default!).ReturnsForAnyArgs(c => TipoDeUsuario.Base.FirstOrDefault(t => t.Codigo == c.Arg<string>()));
        _actual.Rol.Returns(TipoDeUsuario.Direccion);
        _identidad.BuscarPorCorreoAsync(default!).ReturnsForAnyArgs(Result.Exito<CuentaExistente?>(null));
        _identidad.CrearCuentaEInvitarAsync(default!, default!, default!).ReturnsForAnyArgs(Result.Exito(UsuarioId.Nuevo()));
        _identidad.DeshabilitarAsync(default).ReturnsForAnyArgs(Result.Exito());
        _manejadores = new ManejadoresDeUsuarios(_usuarios, tipos, _identidad, _actual, reloj);
    }

    private static CrearUsuarioInterno Alta(string correo = "ana@fundacion.test", string tipo = TipoDeUsuario.AdministradorFinanciero) =>
        new("Ana", correo, tipo, TipoDeAlcance.Todos, null, false, null);

    [Fact]
    public async Task SoloLaDireccionGestionaUsuarios()
    {
        _actual.Rol.Returns(TipoDeUsuario.Coordinador);

        (await _manejadores.Handle(Alta(), default)).Error.Should().Be(Error.AccesoDenegado);
        await _identidad.DidNotReceiveWithAnyArgs().CrearCuentaEInvitarAsync(default!, default!, default!);
    }

    [Fact]
    public async Task CA_75_2_CorreoDeUnBecario_NoCreaLaCuenta()
    {
        _identidad.BuscarPorCorreoAsync(default!).ReturnsForAnyArgs(
            Result.Exito<CuentaExistente?>(new CuentaExistente(UsuarioId.Nuevo(), new[] { "Becario" })));

        (await _manejadores.Handle(Alta(), default)).Error.Should().Be(UsuariosErrors.CorreoDePostulante);
        await _identidad.DidNotReceiveWithAnyArgs().CrearCuentaEInvitarAsync(default!, default!, default!);
        _usuarios.DidNotReceiveWithAnyArgs().Agregar(default!);
    }

    [Fact]
    public async Task UnAltaInvalidaNoTocaKeycloak()
    {
        var externoFinanciero = Alta() with { Externo = true, Institucion = "UCV" };

        (await _manejadores.Handle(externoFinanciero, default)).Error.Should().Be(UsuariosErrors.ExternoSoloDeComite);
        await _identidad.DidNotReceiveWithAnyArgs().CrearCuentaEInvitarAsync(default!, default!, default!);
    }

    [Fact]
    public async Task ConKeycloakCaido_NoSeGuardaNada()
    {
        _identidad.CrearCuentaEInvitarAsync(default!, default!, default!).ReturnsForAnyArgs(
            Result.Fallo<UsuarioId>(ErroresDeIdentidad.ProveedorNoDisponible));

        (await _manejadores.Handle(Alta(), default)).Error.Should().Be(ErroresDeIdentidad.ProveedorNoDisponible);
        _usuarios.DidNotReceiveWithAnyArgs().Agregar(default!);
    }

    [Fact]
    public async Task CA_75_7_LaUnicaDireccionNoSeDesactivaNiCambiaDeTipo()
    {
        var direccion = Usuario.CrearInterno(UsuarioId.Nuevo(), Correo.Crear("dir@f.test").Valor, "Dir",
            TipoDeUsuario.Base.Single(t => t.EsDireccion), Alcance.Todos, DateTimeOffset.UtcNow).Valor;
        _usuarios.ObtenerAsync(direccion.Id).Returns(direccion);
        _usuarios.BloquearYContarDireccionesActivasAsync().ReturnsForAnyArgs(1);

        (await _manejadores.Handle(new DesactivarUsuario(direccion.Id.Valor, "salida"), default)).Error.Should().Be(UsuariosErrors.UltimaDireccion);
        (await _manejadores.Handle(new CambiarTipoYAlcanceDeUsuario(direccion.Id.Valor, TipoDeUsuario.Coordinador, TipoDeAlcance.Todos, null), default))
            .Error.Should().Be(UsuariosErrors.UltimaDireccion);
        direccion.Estado.Should().Be(EstadoDeUsuario.Activo);

        _usuarios.BloquearYContarDireccionesActivasAsync().ReturnsForAnyArgs(2);
        (await _manejadores.Handle(new DesactivarUsuario(direccion.Id.Valor, "salida"), default)).EsExito.Should().BeTrue();
        await _identidad.Received(1).DeshabilitarAsync(direccion.Id);
    }
}
