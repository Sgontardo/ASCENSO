using Ascenso.Programas.Application.Autorizacion;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Behaviors;

/// <summary>
/// Autorización dinámica D-A7-08 + 2FA + PersonalInterno + fail-closed 503 (Tareas 4.1 y 4.2).
/// </summary>
public class AutorizacionDinamicaTests
{
    [RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
    [RequierePermiso(PermisosDeProgramas.RegistrarProgramas)]
    public sealed record ComandoDeRegistro(Guid ProgramaId) : IRequest<Result>, ICommand, IOperacionDelPrograma;

    [RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
    [RequierePermiso(PermisosDeProgramas.ConfigurarProgramas)]
    public sealed record ComandoDeConfiguracion(Guid ProgramaId) : IRequest<Result>, ICommand, IOperacionDelPrograma;

    [RequiereTipoDeUsuario(TiposDeUsuario.Coordinador, Requiere2FA = false)]
    [RequierePermiso(PermisosDeProgramas.ConfigurarProgramas)]
    public sealed record ComandoSinSegundoFactor : IRequest<Result>, ICommand;

    [RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
    [RequierePermiso(PermisosDeProgramas.RegistrarProgramas)]
    public sealed record ConsultaDeIntegracion : IRequest<Result<int>>;

    [RequiereTipoDeUsuario(TiposDeUsuario.Postulante, Requiere2FA = false)]
    [RequierePermiso(PermisosDeProgramas.RegistrarProgramas)]
    public sealed record ConsultaDePostulante : IRequest<Result<int>>;

    private static readonly Guid UsuarioId = Guid.NewGuid();
    private static readonly Guid ProgramaId = Guid.NewGuid();

    private static IUsuarioActual Usuario(string rol, bool con2FA = true, Guid? id = null)
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.Rol.Returns(rol);
        actual.Tiene2FA.Returns(con2FA);
        actual.UsuarioId.Returns(id ?? UsuarioId);
        return actual;
    }

    private static ContextoDeAutorizacion Contexto(
        bool activo = true,
        string alcance = "Todos",
        IEnumerable<Guid>? programas = null,
        params string[] permisos) =>
        new(UsuarioId, activo, "PersonalInterno", permisos.ToHashSet(StringComparer.Ordinal), alcance,
            (programas ?? []).ToHashSet());

    private static RequestHandlerDelegate<Result> Next()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Success());
        return next;
    }

    private static ProgramaDeBeca Programa() => ProgramaDeBeca.Registrar(
        NombrePrograma.Crear("Beca Dinámica").Valor, null, Guid.NewGuid(), Cobertura.Total(),
        Cupo.Crear(5).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
        [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(10_000m).Valor)], DateTimeOffset.UtcNow).Valor;

    [Fact]
    public async Task PermisoConcedido_EjecutaElHandler()
    {
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>())
            .Returns(Contexto(permisos: PermisosDeProgramas.RegistrarProgramas));
        var next = Next();
        var behavior = new AutorizacionBehavior<ComandoDeRegistro, Result>(Usuario(TiposDeUsuario.Direccion), auth);

        var resultado = await behavior.Handle(new ComandoDeRegistro(ProgramaId), next, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await next.Received(1).Invoke();
    }

    [Fact]
    public async Task PermisoDenegado_Devuelve403_SinEjecutarHandler()
    {
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>()).Returns(Contexto());
        var next = Next();
        var behavior = new AutorizacionBehavior<ComandoDeRegistro, Result>(Usuario(TiposDeUsuario.Direccion), auth);

        var resultado = await behavior.Handle(new ComandoDeRegistro(ProgramaId), next, CancellationToken.None);

        resultado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task UsuarioInactivo_Devuelve403_AunqueTengaPermiso()
    {
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>())
            .Returns(Contexto(activo: false, permisos: PermisosDeProgramas.RegistrarProgramas));
        var behavior = new AutorizacionBehavior<ComandoDeRegistro, Result>(Usuario(TiposDeUsuario.Direccion), auth);

        var resultado = await behavior.Handle(new ComandoDeRegistro(ProgramaId), Next(), CancellationToken.None);

        resultado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Fact]
    public async Task AutorizacionDevuelveNull_Devuelve503FailClosed()
    {
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>())
            .Returns((ContextoDeAutorizacion?)null);
        var next = Next();
        var behavior = new AutorizacionBehavior<ComandoDeRegistro, Result>(Usuario(TiposDeUsuario.Direccion), auth);

        var resultado = await behavior.Handle(new ComandoDeRegistro(ProgramaId), next, CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Integracion.AutorizacionNoDisponible");
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task PersonalInternoConPermiso_PasaAunqueRequiereTipoListeRolBase()
    {
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>())
            .Returns(Contexto(permisos: PermisosDeProgramas.RegistrarProgramas));
        var next = Next();
        var behavior = new AutorizacionBehavior<ComandoDeRegistro, Result>(Usuario(TiposDeUsuario.PersonalInterno), auth);

        var resultado = await behavior.Handle(new ComandoDeRegistro(ProgramaId), next, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await next.Received(1).Invoke();
    }

    [Fact]
    public async Task PersonalInternoSinPermiso_Devuelve403()
    {
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>()).Returns(Contexto());
        var behavior = new AutorizacionBehavior<ComandoDeRegistro, Result>(Usuario(TiposDeUsuario.PersonalInterno), auth);

        var resultado = await behavior.Handle(new ComandoDeRegistro(ProgramaId), Next(), CancellationToken.None);

        resultado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Fact]
    public async Task PersonalInternoSin2FA_Devuelve403_SinConsultarAutorizacion()
    {
        var auth = Substitute.For<IAutorizacion>();
        var behavior = new AutorizacionBehavior<ComandoDeRegistro, Result>(
            Usuario(TiposDeUsuario.PersonalInterno, con2FA: false), auth);

        var resultado = await behavior.Handle(new ComandoDeRegistro(ProgramaId), Next(), CancellationToken.None);

        resultado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        await auth.DidNotReceiveWithAnyArgs().ObtenerContextoAsync(default, default);
    }

    [Fact]
    public async Task RolesM2M_ExternosYSistema_NoConsultarAutorizacion()
    {
        var auth = Substitute.For<IAutorizacion>();
        var next = Substitute.For<RequestHandlerDelegate<Result<int>>>();
        next.Invoke().Returns(Result.Success(7));

        var integracion = await new AutorizacionBehavior<ConsultaDeIntegracion, Result<int>>(
            Usuario(TiposDeUsuario.Integracion, con2FA: false), auth).Handle(new ConsultaDeIntegracion(), next, default);
        var postulante = await new AutorizacionBehavior<ConsultaDePostulante, Result<int>>(
            Usuario(TiposDeUsuario.Postulante, con2FA: false), auth).Handle(new ConsultaDePostulante(), next, default);
        var sistema = await new AutorizacionBehavior<ComandoDeRegistro, Result>(
            Usuario("Sistema", con2FA: false), auth).Handle(new ComandoDeRegistro(ProgramaId), Next(), default);

        // El rol Sistema no está declarado en el request: se rechaza sin consultar autorización.
        sistema.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        integracion.Valor.Should().Be(7);
        postulante.Valor.Should().Be(7);
        await auth.DidNotReceiveWithAnyArgs().ObtenerContextoAsync(default, default);
    }

    [Fact]
    public async Task SinIAutorizacion_ConservaFallbackDeTipoDeUsuarioYSegundoFactor()
    {
        var permitido = await new AutorizacionBehavior<ComandoDeRegistro, Result>(
            Usuario(TiposDeUsuario.Direccion)).Handle(new ComandoDeRegistro(ProgramaId), Next(), default);
        var denegado = await new AutorizacionBehavior<ComandoDeRegistro, Result>(
            Usuario(TiposDeUsuario.Coordinador)).Handle(new ComandoDeRegistro(ProgramaId), Next(), default);
        var sin2fa = await new AutorizacionBehavior<ComandoSinSegundoFactor, Result>(
            Usuario(TiposDeUsuario.Coordinador, con2FA: true)).Handle(new ComandoSinSegundoFactor(), Next(), default);

        permitido.EsExito.Should().BeTrue();
        denegado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        sin2fa.EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task AlcancePersonalInterno_DentroDeAlcance_Pasa()
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>())
            .Returns(Contexto(alcance: "Programas", programas: [programa.Id], permisos: PermisosDeProgramas.ConfigurarProgramas));
        var next = Next();
        var behavior = new AlcanceDelProgramaBehavior<ComandoDeConfiguracion, Result>(
            Usuario(TiposDeUsuario.PersonalInterno), repo, auth);

        var resultado = await behavior.Handle(new ComandoDeConfiguracion(programa.Id), next, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await next.Received(1).Invoke();
    }

    [Fact]
    public async Task AlcancePersonalInterno_FueraDeAlcance_Devuelve403()
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>())
            .Returns(Contexto(alcance: "Programas", programas: [Guid.NewGuid()]));
        var behavior = new AlcanceDelProgramaBehavior<ComandoDeConfiguracion, Result>(
            Usuario(TiposDeUsuario.PersonalInterno), repo, auth);

        var resultado = await behavior.Handle(new ComandoDeConfiguracion(programa.Id), Next(), CancellationToken.None);

        resultado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Fact]
    public async Task AlcancePersonalInterno_AutorizacionNull_Devuelve503()
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(UsuarioId, Arg.Any<CancellationToken>())
            .Returns((ContextoDeAutorizacion?)null);
        var behavior = new AlcanceDelProgramaBehavior<ComandoDeConfiguracion, Result>(
            Usuario(TiposDeUsuario.PersonalInterno), repo, auth);

        var resultado = await behavior.Handle(new ComandoDeConfiguracion(programa.Id), Next(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Integracion.AutorizacionNoDisponible");
    }

    [Fact]
    public async Task AlcanceCoordinador_MantieneVerificacionDeResponsable()
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var auth = Substitute.For<IAutorizacion>();
        auth.ObtenerContextoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Contexto(permisos: PermisosDeProgramas.ConfigurarProgramas));
        var behavior = new AlcanceDelProgramaBehavior<ComandoDeConfiguracion, Result>(
            Usuario(TiposDeUsuario.Coordinador, id: Guid.NewGuid()), repo, auth);

        var resultado = await behavior.Handle(new ComandoDeConfiguracion(programa.Id), Next(), CancellationToken.None);

        resultado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }
}
