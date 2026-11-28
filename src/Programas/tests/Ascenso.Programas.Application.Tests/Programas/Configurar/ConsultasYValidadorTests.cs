using Ascenso.Programas.Application.Programas.Configurar;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Configurar;

/// <summary>
/// HU-27 tarea 3.7: consultas de configuración y universidades elegibles, y validador de formato.
/// </summary>
public class ConsultasYValidadorTests
{
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IUniversidadesElegiblesReader _universidades = Substitute.For<IUniversidadesElegiblesReader>();
    private readonly ProgramaDeBeca _programa = Programa();

    public ConsultasYValidadorTests()
    {
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _universidades.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(Catalogo());
    }

    // ── ObtenerUniversidadesElegibles (CA-27.2, CA-27.3) ──────────────────────

    [Fact]
    public async Task UniversidadesElegibles_CA272_SoloDevuelveLasDeConvenioVigenteConSusCarreras()
    {
        var handler = new ObtenerUniversidadesElegiblesHandler(_universidades);

        var r = await handler.Handle(new ObtenerUniversidadesElegiblesQuery(_programa.Id), CancellationToken.None);

        r.Valor.Should().ContainSingle().Which.UniversidadId.Should().Be(UniversidadVigente);
        r.Valor[0].Carreras.Select(c => c.CarreraId).Should().BeEquivalentTo([Ingenieria, Derecho]);
    }

    // ── ObtenerConfiguracion ──────────────────────────────────────────────────

    [Fact]
    public async Task ObtenerConfiguracion_SinGuardar_DevuelveEstadoYFaltantes()
    {
        var handler = new ObtenerConfiguracionHandler(_programas);

        var r = await handler.Handle(new ObtenerConfiguracionQuery(_programa.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        r.Valor.ExigeCompromiso.Should().BeTrue();
        r.Valor.Universidades.Should().BeEmpty();
        r.Valor.Faltantes.Should().NotBeEmpty();
    }

    [Fact]
    public async Task ObtenerConfiguracion_ConfiguracionGuardada_DevuelveLosDatosSinFaltantes()
    {
        var guardar = new GuardarConfiguracionDelProgramaHandler(_programas, _universidades, Coordinador(), Reloj(), Substitute.For<MediatR.IPublisher>());
        await guardar.Handle(GuardarCompleto(_programa.Id), CancellationToken.None);
        var handler = new ObtenerConfiguracionHandler(_programas);

        var r = await handler.Handle(new ObtenerConfiguracionQuery(_programa.Id), CancellationToken.None);

        r.Valor.Universidades.Should().ContainSingle().Which.CarreraIds.Should().HaveCount(2);
        r.Valor.Condiciones.Should().ContainSingle().Which.Nombre.Should().Be("Promedio mínimo");
        r.Valor.Renovacion!.PromedioMinimo.Should().Be(14m);
        r.Valor.Plazos!.DiasParaResponderOferta.Should().Be(10);
        r.Valor.TextoDelCompromiso.Should().Be("Obligaciones del becario.");
        r.Valor.Faltantes.Should().BeEmpty();
    }

    [Fact]
    public async Task ObtenerConfiguracion_ProgramaInexistente_NoEncontrado()
    {
        var handler = new ObtenerConfiguracionHandler(_programas);

        var r = await handler.Handle(new ObtenerConfiguracionQuery(Guid.NewGuid()), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    // ── Validador de formato (acumula todos los errores) ──────────────────────

    private static readonly GuardarConfiguracionDelProgramaValidator Validador = new();

    [Fact]
    public void Validador_ComandoCompleto_EsValido()
    {
        Validador.Validate(GuardarCompleto(Guid.NewGuid())).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validador_FA1_ComandoVacio_EsValido()
    {
        Validador.Validate(new GuardarConfiguracionDelProgramaCommand(Guid.NewGuid(), [], [], null, null, null))
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validador_ProgramaIdVacio_EsInvalido()
    {
        Validador.Validate(GuardarCompleto(Guid.Empty)).Errors
            .Should().Contain(e => e.PropertyName == nameof(GuardarConfiguracionDelProgramaCommand.ProgramaId));
    }

    [Fact]
    public void Validador_ListasNulas_SonInvalidas()
    {
        var cmd = new GuardarConfiguracionDelProgramaCommand(Guid.NewGuid(), null!, null!, null, null, null);

        Validador.Validate(cmd).Errors.Select(e => e.PropertyName)
            .Should().Contain([nameof(cmd.Universidades), nameof(cmd.Condiciones)]);
    }

    [Fact]
    public void Validador_AcumulaTodosLosErroresEnUnaRespuesta()
    {
        var cmd = GuardarCompleto(Guid.Empty,
            universidades: [new UniversidadElegibleDto(Guid.Empty, [])],
            condiciones: [new CondicionDePermanenciaDto("", TipoDeDato.Numero, null, null, true, null, false)],
            plazos: new PlazosDelProgramaDto(-1, null, null, null, null),
            texto: new string('a', 10_001));

        Validador.Validate(cmd).Errors.Should().HaveCountGreaterThanOrEqualTo(5);
    }
}
