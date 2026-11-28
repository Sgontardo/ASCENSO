using Ascenso.Programas.Application.Autorizacion;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Behaviors;

/// <summary>
/// HU-27 tareas 3.1 y 3.2: autorización declarada por comando (tipo de usuario + 2FA)
/// y alcance del Coordinador responsable (CA-27.6, RN-12).
/// </summary>
public class AutorizacionYAlcanceTests
{
    public sealed record ComandoSinAtributo : IRequest<Result>, ICommand;

    [RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
    public sealed record ComandoDelCoordinador(Guid ProgramaId) : IRequest<Result>, ICommand, IOperacionDelPrograma;

    [RequiereTipoDeUsuario(TiposDeUsuario.Direccion, TiposDeUsuario.AdministradorFinanciero)]
    public sealed record ComandoDeDireccionOFinanzas : IRequest<Result>, ICommand;

    [RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
    public sealed record ConsultaDelCoordinador(Guid ProgramaId) : IRequest<Result<int>>, IOperacionDelPrograma;

    private static readonly Guid CoordinadorResponsable = Guid.NewGuid();

    private static IUsuarioActual Usuario(string tipo, bool con2FA = true, Guid? id = null)
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.Rol.Returns(tipo);
        actual.Tiene2FA.Returns(con2FA);
        actual.UsuarioId.Returns(id ?? Guid.NewGuid());
        return actual;
    }

    private static RequestHandlerDelegate<Result> NextExitoso()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Success());
        return next;
    }

    private static ProgramaDeBeca Programa() => ProgramaDeBeca.Registrar(
        NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
        Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, true,
        CoordinadorResponsable, [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(50_000m).Valor)],
        DateTimeOffset.UtcNow).Valor;

    // ── AutorizacionBehavior ──────────────────────────────────────────────────

    [Fact]
    public async Task Autorizacion_ComandoSinAtributo_AccesoDenegadoPorDefecto()
    {
        var next = NextExitoso();
        var behavior = new AutorizacionBehavior<ComandoSinAtributo, Result>(Usuario(TiposDeUsuario.Direccion));

        var r = await behavior.Handle(new ComandoSinAtributo(), next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Autorizacion_CA2706_DireccionEnComandoDelCoordinador_AccesoDenegado()
    {
        // Escenario "Dirección no configura"
        var next = NextExitoso();
        var behavior = new AutorizacionBehavior<ComandoDelCoordinador, Result>(Usuario(TiposDeUsuario.Direccion));

        var r = await behavior.Handle(new ComandoDelCoordinador(Guid.NewGuid()), next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Autorizacion_RN12_CoordinadorSin2FA_AccesoDenegado()
    {
        var next = NextExitoso();
        var behavior = new AutorizacionBehavior<ComandoDelCoordinador, Result>(Usuario(TiposDeUsuario.Coordinador, con2FA: false));

        var r = await behavior.Handle(new ComandoDelCoordinador(Guid.NewGuid()), next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Autorizacion_CoordinadorCon2FA_EjecutaNext()
    {
        var next = NextExitoso();
        var behavior = new AutorizacionBehavior<ComandoDelCoordinador, Result>(Usuario(TiposDeUsuario.Coordinador));

        var r = await behavior.Handle(new ComandoDelCoordinador(Guid.NewGuid()), next, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await next.Received(1).Invoke();
    }

    [Theory]
    [InlineData(TiposDeUsuario.Direccion)]
    [InlineData(TiposDeUsuario.AdministradorFinanciero)]
    public async Task Autorizacion_VariosTiposPermitidos_CualquieraPasa(string tipo)
    {
        var next = NextExitoso();
        var behavior = new AutorizacionBehavior<ComandoDeDireccionOFinanzas, Result>(Usuario(tipo));

        var r = await behavior.Handle(new ComandoDeDireccionOFinanzas(), next, CancellationToken.None);

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task Autorizacion_TipoDeUsuarioSinDistinguirMayusculas()
    {
        var next = NextExitoso();
        var behavior = new AutorizacionBehavior<ComandoDelCoordinador, Result>(Usuario("coordinador"));

        var r = await behavior.Handle(new ComandoDelCoordinador(Guid.NewGuid()), next, CancellationToken.None);

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task Autorizacion_HU26_RegistrarPrograma_DeclaraDireccion()
    {
        // Los comandos de la HU-26 conservan su comportamiento: Dirección con 2FA
        var next = Substitute.For<RequestHandlerDelegate<Result<ProgramaRegistradoDto>>>();
        var behavior = new AutorizacionBehavior<RegistrarProgramaCommand, Result<ProgramaRegistradoDto>>(Usuario(TiposDeUsuario.Coordinador));

        var r = await behavior.Handle(
            new RegistrarProgramaCommand("Beca", null, Guid.NewGuid(), new CoberturaDto(TipoCobertura.Total), 1, 1, false, false, Guid.NewGuid(), []),
            next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Fact]
    public async Task Autorizacion_AplicaTambienAConsultas()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result<int>>>();
        var behavior = new AutorizacionBehavior<ConsultaDelCoordinador, Result<int>>(Usuario(TiposDeUsuario.Direccion));

        var r = await behavior.Handle(new ConsultaDelCoordinador(Guid.NewGuid()), next, CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    // ── AlcanceDelProgramaBehavior ────────────────────────────────────────────

    [Fact]
    public async Task Alcance_CA2706_CoordinadorNoResponsable_AccesoDenegado()
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var next = NextExitoso();
        var behavior = new AlcanceDelProgramaBehavior<ComandoDelCoordinador, Result>(
            Usuario(TiposDeUsuario.Coordinador, id: Guid.NewGuid()), repo);

        var r = await behavior.Handle(new ComandoDelCoordinador(programa.Id), next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Alcance_CoordinadorResponsable_EjecutaNext()
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var next = NextExitoso();
        var behavior = new AlcanceDelProgramaBehavior<ComandoDelCoordinador, Result>(
            Usuario(TiposDeUsuario.Coordinador, id: CoordinadorResponsable), repo);

        var r = await behavior.Handle(new ComandoDelCoordinador(programa.Id), next, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await next.Received(1).Invoke();
    }

    [Fact]
    public async Task Alcance_ProgramaInexistente_NoEncontrado()
    {
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);
        var next = NextExitoso();
        var behavior = new AlcanceDelProgramaBehavior<ComandoDelCoordinador, Result>(
            Usuario(TiposDeUsuario.Coordinador, id: CoordinadorResponsable), repo);

        var r = await behavior.Handle(new ComandoDelCoordinador(Guid.NewGuid()), next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Alcance_RequestQueNoEsDelPrograma_NoConsultaElRepositorio()
    {
        var repo = Substitute.For<IProgramaRepository>();
        var next = NextExitoso();
        var behavior = new AlcanceDelProgramaBehavior<ComandoDeDireccionOFinanzas, Result>(Usuario(TiposDeUsuario.Direccion), repo);

        var r = await behavior.Handle(new ComandoDeDireccionOFinanzas(), next, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await repo.DidNotReceiveWithAnyArgs().ObtenerPorIdAsync(default, default);
    }

    [Fact]
    public async Task Alcance_TrasCambiarElCoordinador_ElAnteriorPierdeAcceso()
    {
        // HU-26 FA-6 + CA-27.6: el Coordinador anterior pierde acceso a las acciones del programa
        var programa = Programa();
        programa.AsignarCoordinador(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var behavior = new AlcanceDelProgramaBehavior<ComandoDelCoordinador, Result>(
            Usuario(TiposDeUsuario.Coordinador, id: CoordinadorResponsable), repo);

        var r = await behavior.Handle(new ComandoDelCoordinador(programa.Id), NextExitoso(), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    [Fact]
    public async Task Alcance_ConsultaDeCoordinadorNoResponsable_DevuelveFalloTipado()
    {
        var programa = Programa();
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var next = Substitute.For<RequestHandlerDelegate<Result<int>>>();
        var behavior = new AlcanceDelProgramaBehavior<ConsultaDelCoordinador, Result<int>>(
            Usuario(TiposDeUsuario.Coordinador), repo);

        var r = await behavior.Handle(new ConsultaDelCoordinador(programa.Id), next, CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }
}
