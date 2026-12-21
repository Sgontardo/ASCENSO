using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comportamientos;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Comportamientos;

[RequierePermiso(PermisosDeEvaluacion.ConfigurarRubrica)]
internal sealed record ComandoConUnPermiso(Guid ProgramaId)
    : IRequest<Result<int>>, IComando, IRequiereProgramaACargo;

[RequierePermiso(PermisosDeEvaluacion.ConfigurarRubrica, PermisosDeEvaluacion.EmitirRanking)]
internal sealed record ComandoConDosPermisos(Guid ProgramaId) : IRequest<Result<int>>, IComando;

internal sealed record ComandoSinPermiso(Guid ProgramaId)
    : IRequest<Result<int>>, IComando, IRequiereProgramaACargo;

/// <summary>
/// Autorización dinámica por permiso D-A7-08 y alcance (Tareas 4.1 y 4.2): verificación por atributo, 2FA, usuario
/// activo, rol Sistema y fail-closed 503 cuando <see cref="IAutorizacion"/> no devuelve contexto.
/// </summary>
public class AutorizacionBehaviorTests
{
    private readonly IAutorizacion _autorizacion = Substitute.For<IAutorizacion>();
    private readonly ProgramaId _programa = ProgramaId.Nuevo();

    private static ContextoDeAutorizacion Contexto(
        Guid usuarioId, bool activo = true, string alcance = "Programas",
        params string[] permisos) =>
        new(usuarioId, activo, "Coordinador", permisos.ToHashSet(StringComparer.Ordinal), alcance,
            new HashSet<Guid>());

    private static ContextoDeAutorizacion ContextoConProgramas(
        Guid usuarioId, string alcance, params Guid[] programas) =>
        new(usuarioId, true, "Coordinador",
            new HashSet<string>(StringComparer.Ordinal) { PermisosDeEvaluacion.ConfigurarRubrica },
            alcance, programas.ToHashSet());

    [Fact]
    public async Task PermisoPresente_EjecutaElHandler()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador" };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(Contexto(usuario.Id.Valor, permisos: PermisosDeEvaluacion.ConfigurarRubrica));
        var behavior = new AutorizacionBehavior<ComandoConUnPermiso, Result<int>>(usuario, _autorizacion);
        var ejecutado = false;

        var resultado = await behavior.Handle(new ComandoConUnPermiso(_programa.Valor), () =>
        {
            ejecutado = true;
            return Task.FromResult<Result<int>>(7);
        }, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(7);
        ejecutado.Should().BeTrue();
    }

    [Fact]
    public async Task SemanticaOr_ConCualquieraDeLosPermisos_EjecutaElHandler()
    {
        var usuario = new UsuarioDePrueba { Rol = "PersonalInterno" };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(Contexto(usuario.Id.Valor, permisos: PermisosDeEvaluacion.EmitirRanking));
        var behavior = new AutorizacionBehavior<ComandoConDosPermisos, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoConDosPermisos(_programa.Valor),
            () => Task.FromResult<Result<int>>(5), CancellationToken.None);

        resultado.Valor.Should().Be(5);
    }

    [Fact]
    public async Task PermisoAusente_DevuelveAccesoDenegado_SinEjecutarHandler()
    {
        var usuario = new UsuarioDePrueba { Rol = "PersonalInterno" };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(Contexto(usuario.Id.Valor));
        var behavior = new AutorizacionBehavior<ComandoConUnPermiso, Result<int>>(usuario, _autorizacion);
        var ejecutado = false;

        var resultado = await behavior.Handle(new ComandoConUnPermiso(_programa.Valor), () =>
        {
            ejecutado = true;
            return Task.FromResult<Result<int>>(1);
        }, CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        ejecutado.Should().BeFalse();
    }

    [Fact]
    public async Task UsuarioInactivo_DevuelveAccesoDenegado_AunqueTengaElPermiso()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador" };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(Contexto(usuario.Id.Valor, activo: false, permisos: PermisosDeEvaluacion.ConfigurarRubrica));
        var behavior = new AutorizacionBehavior<ComandoConUnPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoConUnPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task SinSegundoFactor_DevuelveAccesoDenegado_SinConsultarAutorizacion()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador", Tiene2FA = false };
        var behavior = new AutorizacionBehavior<ComandoConUnPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoConUnPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _autorizacion.DidNotReceiveWithAnyArgs()
            .ObtenerContextoAsync(default, default);
    }

    [Fact]
    public async Task AutorizacionNoDisponible_Devuelve503_SinEjecutarHandler()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador" };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns((ContextoDeAutorizacion?)null);
        var behavior = new AutorizacionBehavior<ComandoConUnPermiso, Result<int>>(usuario, _autorizacion);
        var ejecutado = false;

        var resultado = await behavior.Handle(new ComandoConUnPermiso(_programa.Valor), () =>
        {
            ejecutado = true;
            return Task.FromResult<Result<int>>(1);
        }, CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Integracion.AutorizacionNoDisponible");
        ejecutado.Should().BeFalse();
    }

    [Fact]
    public async Task RolSistema_DelegaSinConsultarPermisosNiSegundoFactor()
    {
        var usuario = new UsuarioDePrueba { Rol = "Sistema", Tiene2FA = false };
        var behavior = new AutorizacionBehavior<ComandoConUnPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoConUnPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(9), CancellationToken.None);

        resultado.Valor.Should().Be(9);
        await _autorizacion.DidNotReceiveWithAnyArgs().ObtenerContextoAsync(default, default);
    }

    [Fact]
    public async Task SinIAutorizacionRegistrada_DelegaSinVerificarPermiso()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador", Tiene2FA = false };
        var behavior = new AutorizacionBehavior<ComandoConUnPermiso, Result<int>>(usuario);

        var resultado = await behavior.Handle(new ComandoConUnPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(4), CancellationToken.None);

        resultado.Valor.Should().Be(4);
    }

    [Fact]
    public async Task RequestSinAtributo_DelegaSinConsultarAutorizacion()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador", Tiene2FA = false };
        var behavior = new AutorizacionBehavior<ComandoSinPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoSinPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(2), CancellationToken.None);

        resultado.Valor.Should().Be(2);
        await _autorizacion.DidNotReceiveWithAnyArgs().ObtenerContextoAsync(default, default);
    }

    // ── AlcanceDelProgramaBehavior con autorización dinámica ──

    [Fact]
    public async Task AlcanceDinamico_Todos_PermiteProgramaFueraDelAlcanceLegado()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador", ProgramasACargo = new HashSet<ProgramaId>() };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(ContextoConProgramas(usuario.Id.Valor, "Todos"));
        var behavior = new AlcanceDelProgramaBehavior<ComandoSinPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoSinPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(6), CancellationToken.None);

        resultado.Valor.Should().Be(6);
    }

    [Fact]
    public async Task AlcanceDinamico_Programas_DeniegaProgramaNoIncluido()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador", ProgramasACargo = new HashSet<ProgramaId> { _programa } };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(ContextoConProgramas(usuario.Id.Valor, "Programas", Guid.NewGuid()));
        var behavior = new AlcanceDelProgramaBehavior<ComandoSinPermiso, Result<int>>(usuario, _autorizacion);
        var ejecutado = false;

        var resultado = await behavior.Handle(new ComandoSinPermiso(_programa.Valor), () =>
        {
            ejecutado = true;
            return Task.FromResult<Result<int>>(1);
        }, CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        ejecutado.Should().BeFalse();
    }

    [Fact]
    public async Task AlcanceDinamico_Programas_PermiteProgramaIncluido()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador" };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(ContextoConProgramas(usuario.Id.Valor, "Programas", _programa.Valor));
        var behavior = new AlcanceDelProgramaBehavior<ComandoSinPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoSinPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(8), CancellationToken.None);

        resultado.Valor.Should().Be(8);
    }

    [Fact]
    public async Task AlcanceDinamico_UsuarioInactivo_DevuelveAccesoDenegado()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador" };
        var inactivo = new ContextoDeAutorizacion(usuario.Id.Valor, false, "Coordinador",
            new HashSet<string>(), "Todos", new HashSet<Guid>());
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns(inactivo);
        var behavior = new AlcanceDelProgramaBehavior<ComandoSinPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoSinPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task AlcanceDinamico_AutorizacionNull_Devuelve503()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador" };
        _autorizacion.ObtenerContextoAsync(usuario.Id.Valor, Arg.Any<CancellationToken>())
            .Returns((ContextoDeAutorizacion?)null);
        var behavior = new AlcanceDelProgramaBehavior<ComandoSinPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoSinPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Integracion.AutorizacionNoDisponible");
    }

    [Fact]
    public async Task AlcanceDinamico_RolSistema_DelegaSinConsultar()
    {
        var usuario = new UsuarioDePrueba { Rol = "Sistema", ProgramasACargo = new HashSet<ProgramaId>() };
        var behavior = new AlcanceDelProgramaBehavior<ComandoSinPermiso, Result<int>>(usuario, _autorizacion);

        var resultado = await behavior.Handle(new ComandoSinPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(3), CancellationToken.None);

        resultado.Valor.Should().Be(3);
        await _autorizacion.DidNotReceiveWithAnyArgs().ObtenerContextoAsync(default, default);
    }

    [Fact]
    public async Task AlcanceSinIAutorizacion_MantieneFallbackPorProgramasACargo()
    {
        var usuario = new UsuarioDePrueba { Rol = "Coordinador", ProgramasACargo = new HashSet<ProgramaId> { _programa } };
        var behavior = new AlcanceDelProgramaBehavior<ComandoSinPermiso, Result<int>>(usuario);

        var permitido = await behavior.Handle(new ComandoSinPermiso(_programa.Valor),
            () => Task.FromResult<Result<int>>(6), CancellationToken.None);
        var denegado = await behavior.Handle(new ComandoSinPermiso(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        permitido.Valor.Should().Be(6);
        denegado.Error.Should().Be(Error.AccesoDenegado);
    }
}
