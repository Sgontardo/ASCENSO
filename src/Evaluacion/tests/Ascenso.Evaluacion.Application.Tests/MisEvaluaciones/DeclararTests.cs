using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation.TestHelper;
using static Ascenso.Evaluacion.Application.Tests.MisEvaluaciones.EscenarioDelEvaluador;

namespace Ascenso.Evaluacion.Application.Tests.MisEvaluaciones;

/// <summary>HU-17: comandos DeclararSinConflicto y DeclararConflictoDeInteres (CA-17.2, CA-17.3, FA-3, FA-5, RD-56, RD-59).</summary>
public class DeclararTests
{
    private readonly EscenarioDelEvaluador _e = new();

    private DeclararSinConflictoHandler SinConflicto() => new(_e.Evaluaciones, _e.Ciclos, _e.Evaluador, new RelojFijo());

    private DeclararConflictoDeInteresHandler ConConflicto() =>
        new(_e.Evaluaciones, _e.Ciclos, _e.Evaluador, new RelojFijo());

    [Fact]
    public async Task CA_17_2_SinConflicto_RegistraLaDeclaracion_YPermiteVerElExpediente()
    {
        var resultado = await SinConflicto().Handle(new DeclararSinConflicto(_e.Evaluacion.Id.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(new DeclaracionRegistradaDto(
            _e.Evaluacion.Id.Valor, "Asignada", EstadoDeLaDeclaracion.SinConflicto, Ahora, PuedeVerExpediente: true));
        _e.Evaluacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<DeclaracionSinConflictoRegistrada>();
    }

    [Fact]
    public async Task CA_17_3_ConflictoPorParentesco_AnulaLaEvaluacion()
    {
        var resultado = await ConConflicto().Handle(
            new DeclararConflictoDeInteres(_e.Evaluacion.Id.Valor, "Parentesco", "Es mi sobrino"), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(new DeclaracionRegistradaDto(
            _e.Evaluacion.Id.Valor, "Anulada", EstadoDeLaDeclaracion.ConConflicto, Ahora, PuedeVerExpediente: false));
        _e.Evaluacion.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.Conflicto);
        _e.Evaluacion.Declaracion!.Causa.Should().Be(CausaDeConflicto.Parentesco);
        _e.Evaluacion.Declaracion.Explicacion!.Texto.Should().Be("Es mi sobrino");
    }

    [Fact]
    public async Task LaCausaSeAceptaSinDistinguirMayusculas()
    {
        var resultado = await ConConflicto().Handle(
            new DeclararConflictoDeInteres(_e.Evaluacion.Id.Valor, "relacionLaboral", "Trabajamos juntos"), default);

        resultado.EsExito.Should().BeTrue();
        _e.Evaluacion.Declaracion!.Causa.Should().Be(CausaDeConflicto.RelacionLaboral);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task FA_3_RD_59_ExplicacionVacia_SeRechaza_SinCambios(string? explicacion)
    {
        var resultado = await ConConflicto().Handle(
            new DeclararConflictoDeInteres(_e.Evaluacion.Id.Valor, "RelacionLaboral", explicacion), default);

        resultado.Error.Should().Be(EvaluacionErrors.ExplicacionRequerida);
        _e.Evaluacion.Estado.Should().Be(EstadoEvaluacion.Asignada);
        _e.Evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task RD_56_EvaluacionDeOtroEvaluador_NoSeEncuentra_YNoCambia()
    {
        var ajena = _e.Nueva(UsuarioId.Nuevo(), EstadoEvaluacion.Asignada);

        var sin = await SinConflicto().Handle(new DeclararSinConflicto(ajena.Id.Valor), default);
        var con = await ConConflicto().Handle(new DeclararConflictoDeInteres(ajena.Id.Valor, "Otra", "x"), default);

        sin.Error.Should().Be(EvaluacionErrors.NoEncontrado);
        con.Error.Should().Be(EvaluacionErrors.NoEncontrado);
        ajena.Declaracion.Should().BeNull();
        ajena.Estado.Should().Be(EstadoEvaluacion.Asignada);
    }

    [Fact]
    public async Task RD_56_EvaluacionInexistente_NoSeEncuentra() =>
        (await SinConflicto().Handle(new DeclararSinConflicto(Guid.NewGuid()), default))
            .Error.Should().Be(EvaluacionErrors.NoEncontrado);

    [Fact]
    public async Task FA_5_ConLaRevisionCerrada_SeRechaza()
    {
        _e.Ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora).EsExito.Should().BeTrue();

        var sin = await SinConflicto().Handle(new DeclararSinConflicto(_e.Evaluacion.Id.Valor), default);
        var con = await ConConflicto().Handle(
            new DeclararConflictoDeInteres(_e.Evaluacion.Id.Valor, "Parentesco", "Es mi sobrino"), default);

        sin.Error.Should().Be(EvaluacionErrors.RevisionCerrada);
        con.Error.Should().Be(EvaluacionErrors.RevisionCerrada);
    }

    [Fact]
    public async Task RD_58_SobreUnaAnulada_SeRechaza()
    {
        var anulada = _e.Nueva(_e.Evaluador.Id, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado);

        (await SinConflicto().Handle(new DeclararSinConflicto(anulada.Id.Valor), default))
            .Error.Should().Be(EvaluacionErrors.Anulada);
    }

    // ── Validadores (forma → 400) ──

    [Fact]
    public void Validador_SinConflicto_RechazaIdVacio() =>
        new DeclararSinConflictoValidator().TestValidate(new DeclararSinConflicto(Guid.Empty))
            .ShouldHaveValidationErrorFor(c => c.EvaluacionId);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Enemistad")]
    [InlineData("1")]
    public void Validador_Conflicto_RechazaCausaFueraDeLaLista(string? causa) =>
        new DeclararConflictoDeInteresValidator()
            .TestValidate(new DeclararConflictoDeInteres(Guid.NewGuid(), causa, "Explicación"))
            .ShouldHaveValidationErrorFor(c => c.Causa);

    [Fact]
    public void Validador_Conflicto_RechazaExplicacionDeMasDe1000Caracteres() =>
        new DeclararConflictoDeInteresValidator()
            .TestValidate(new DeclararConflictoDeInteres(Guid.NewGuid(), "Otra", new string('x', 1001)))
            .ShouldHaveValidationErrorFor(c => c.Explicacion);

    [Fact]
    public void Validador_Conflicto_AceptaCadaCausaDeLaHu() =>
        Enum.GetNames<CausaDeConflicto>().Should().OnlyContain(causa => new DeclararConflictoDeInteresValidator()
            .TestValidate(new DeclararConflictoDeInteres(Guid.NewGuid(), causa, "Explicación")).IsValid);
}
