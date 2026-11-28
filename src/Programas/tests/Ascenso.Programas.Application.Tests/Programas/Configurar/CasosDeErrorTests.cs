using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Configurar;
using MediatR;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Configurar;

/// <summary>
/// HU-27 tarea 6.2: casos de error que completan la cobertura de ramas de la capa de aplicación.
/// </summary>
public class CasosDeErrorTests
{
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IUniversidadesElegiblesReader _universidades = Substitute.For<IUniversidadesElegiblesReader>();
    private readonly ProgramaDeBeca _programa = Programa();

    public CasosDeErrorTests()
    {
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _universidades.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(Catalogo());
    }

    private GuardarConfiguracionDelProgramaHandler Guardar()
        => new(_programas, _universidades, Coordinador(), Reloj(), Substitute.For<IPublisher>());

    // ── Mapeo DTO → Value Objects ─────────────────────────────────────────────

    [Fact]
    public async Task Guardar_CarreraRepetidaEnLaUniversidad_EsFallo()
    {
        var cmd = GuardarCompleto(_programa.Id, universidades: [new UniversidadElegibleDto(UniversidadVigente, [Ingenieria, Ingenieria])]);

        (await Guardar().Handle(cmd, CancellationToken.None)).Error.Should().Be(ConfiguracionErrors.CarreraRepetida);
    }

    [Fact]
    public async Task Guardar_ListaDeCarrerasNula_SeTomaComoVacia()
    {
        var cmd = GuardarCompleto(_programa.Id, universidades: [new UniversidadElegibleDto(UniversidadVigente, null!)]);

        (await Guardar().Handle(cmd, CancellationToken.None)).EsExito.Should().BeTrue();
        _programa.Configuracion!.Universidades.Single().CarreraIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Guardar_RenovacionInvalida_EsFallo()
    {
        var cmd = GuardarCompleto(_programa.Id) with { Renovacion = new ReglasDeRenovacionDto(25m, 30, false) };

        (await Guardar().Handle(cmd, CancellationToken.None)).Error.Should().Be(ConfiguracionErrors.RenovacionInvalida);
    }

    [Fact]
    public async Task Guardar_PlazoNegativo_EsFallo()
    {
        var cmd = GuardarCompleto(_programa.Id, plazos: new PlazosDelProgramaDto(-1, 15, 180, 20, 5));

        (await Guardar().Handle(cmd, CancellationToken.None)).Error.Codigo.Should().Be(ConfiguracionErrors.CodigoPlazoInvalido);
    }

    [Fact]
    public async Task Guardar_UniversidadRepetida_EsFallo()
    {
        var cmd = GuardarCompleto(_programa.Id, universidades:
        [
            new UniversidadElegibleDto(UniversidadVigente, [Ingenieria]),
            new UniversidadElegibleDto(UniversidadVigente, [Derecho])
        ]);

        (await Guardar().Handle(cmd, CancellationToken.None)).Error.Should().Be(ConfiguracionErrors.UniversidadRepetida);
    }

    [Fact]
    public void Validador_CarrerasNulas_EsInvalido()
    {
        var cmd = GuardarCompleto(Guid.NewGuid(), universidades: [new UniversidadElegibleDto(UniversidadVigente, null!)]);

        new GuardarConfiguracionDelProgramaValidator().Validate(cmd).IsValid.Should().BeFalse();
    }

    // ── Envío sin configuración guardada ──────────────────────────────────────

    [Fact]
    public async Task Enviar_SinConfiguracionGuardada_DevuelveTodosLosFaltantes()
    {
        var handler = new EnviarConfiguracionAAprobacionHandler(_programas, _universidades, Coordinador(), Reloj(), Substitute.For<IPublisher>());

        var r = await handler.Handle(new EnviarConfiguracionAAprobacionCommand(_programa.Id), CancellationToken.None);

        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoIncompleta);
        r.Error.Detalles.Should().Contain(d => d.Codigo == ConfiguracionErrors.CodigoSinUniversidades);
        _programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
    }

    // ── Behaviors ─────────────────────────────────────────────────────────────

    [RequiereTipoDeUsuario(TiposDeUsuario.Coordinador, TiposDeUsuario.Direccion)]
    public sealed record OperacionCompartida(Guid ProgramaId) : IRequest<Result>, IOperacionDelPrograma;

    [RequiereTipoDeUsuario(TiposDeUsuario.Direccion, Requiere2FA = false)]
    public sealed record ConsultaSin2FA : IRequest<Result>;

    [RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
    public sealed record ConsultaQueNoDevuelveResult : IRequest<string>;

    private static IUsuarioActual Usuario(string tipo, bool con2FA = true)
    {
        var u = Substitute.For<IUsuarioActual>();
        u.Rol.Returns(tipo);
        u.Tiene2FA.Returns(con2FA);
        u.UsuarioId.Returns(Guid.NewGuid());
        return u;
    }

    [Fact]
    public async Task Alcance_DireccionSobreUnProgramaExistente_NoExigeSerResponsable()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Success());
        var behavior = new AlcanceDelProgramaBehavior<OperacionCompartida, Result>(Usuario(TiposDeUsuario.Direccion), _programas);

        (await behavior.Handle(new OperacionCompartida(_programa.Id), next, CancellationToken.None)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task Autorizacion_ComandoQueNoExige2FA_PasaSinSegundoFactor()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Success());
        var behavior = new AutorizacionBehavior<ConsultaSin2FA, Result>(Usuario(TiposDeUsuario.Direccion, con2FA: false));

        (await behavior.Handle(new ConsultaSin2FA(), next, CancellationToken.None)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task Autorizacion_RespuestaQueNoEsResult_LanzaExcepcionAlDenegar()
    {
        var next = Substitute.For<RequestHandlerDelegate<string>>();
        var behavior = new AutorizacionBehavior<ConsultaQueNoDevuelveResult, string>(Usuario(TiposDeUsuario.Coordinador));

        var accion = () => behavior.Handle(new ConsultaQueNoDevuelveResult(), next, CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void Atributo_TipoDeUsuarioNulo_NoSePermite()
    {
        new RequiereTipoDeUsuarioAttribute(TiposDeUsuario.Direccion).Permite(null).Should().BeFalse();
    }
}
