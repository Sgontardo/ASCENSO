using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Usuarios;

public class ManejadoresDeTiposTests
{
    private readonly ITiposDeUsuarioRepository _tipos = Substitute.For<ITiposDeUsuarioRepository>();
    private readonly ILecturaDeTipos _lectura = Substitute.For<ILecturaDeTipos>();
    private readonly ICatalogoDeTipos _catalogo = Substitute.For<ICatalogoDeTipos>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly ManejadoresDeTipos _manejadores;
    private readonly ConsultasDeTipos _consultas;
    private readonly TipoDeUsuario _coordinador = TipoDeUsuario.Base.Single(t => t.Codigo == TipoDeUsuario.Coordinador);

    public ManejadoresDeTiposTests()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);
        _actual.Rol.Returns(TipoDeUsuario.Direccion);
        _tipos.ObtenerAsync(TipoDeUsuario.Coordinador).Returns(_coordinador);
        _catalogo.ObtenerVigenteAsync(TipoDeUsuario.Coordinador).Returns(_coordinador);
        _manejadores = new ManejadoresDeTipos(_tipos, _actual, reloj);
        _consultas = new ConsultasDeTipos(_lectura, _catalogo, _actual);
    }

    [Fact]
    public async Task SoloLaDireccionGestionaTipos()
    {
        _actual.Rol.Returns(TipoDeUsuario.Coordinador);

        (await _manejadores.Handle(new CrearTipoDeUsuario("Apoyo", new[] { Permisos.ResponderConsultas }), default))
            .Error.Should().Be(Error.AccesoDenegado);
        _tipos.DidNotReceiveWithAnyArgs().Agregar(default!);
    }

    [Fact]
    public async Task FA_2_NombreRepetido()
    {
        _tipos.ExisteAsync("Apoyo").Returns(true);

        (await _manejadores.Handle(new CrearTipoDeUsuario("apoyo", new[] { Permisos.ResponderConsultas }), default))
            .Error.Should().Be(TiposDeUsuarioErrors.NombreEnUso);
        _tipos.DidNotReceiveWithAnyArgs().Agregar(default!);
    }

    [Fact]
    public async Task CA_76_5_LaVistaPreviaCuentaLosAfectadosSinGuardar()
    {
        _lectura.ContarUsuariosActivosAsync(TipoDeUsuario.Coordinador).Returns(12);

        var vista = await _consultas.Handle(new PrevisualizarCambioDePermisos(TipoDeUsuario.Coordinador,
            _coordinador.Permisos.Append(Permisos.ExportarReportes).ToList()), default);

        vista.Valor.UsuariosAfectados.Should().Be(12);
        vista.Valor.Agregados.Should().Equal(Permisos.ExportarReportes);
        _coordinador.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task LaVistaPreviaRechazaLosChoques() =>
        (await _consultas.Handle(new PrevisualizarCambioDePermisos(TipoDeUsuario.Coordinador,
            _coordinador.Permisos.Append(Permisos.EvaluarPostulaciones).ToList()), default))
        .Error.Codigo.Should().Be("TiposDeUsuario.PermisosIncompatibles");

    [Fact]
    public async Task CA_76_3_ElConteoDeActivosSeTomaConElCandado()
    {
        var apoyo = TipoDeUsuario.Crear("Apoyo", new[] { Permisos.ResponderConsultas }, DateTimeOffset.UtcNow).Valor;
        _tipos.ObtenerAsync("Apoyo").Returns(apoyo);
        _tipos.BloquearYContarUsuariosActivosAsync("Apoyo").Returns(2);

        (await _manejadores.Handle(new EliminarTipoDeUsuario("Apoyo"), default)).Error.Codigo.Should().Be("TiposDeUsuario.TipoEnUso");
        apoyo.Eliminado.Should().BeFalse();
    }

    [Fact]
    public async Task FA_5_BecarioNoSeEdita() =>
        (await _manejadores.Handle(new CambiarPermisosDeTipo("Becario", new[] { Permisos.ExportarReportes }), default))
        .Error.Should().Be(TiposDeUsuarioErrors.RolExternoNoEditable);
}
