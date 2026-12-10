using Ascenso.Evaluacion.Application.Asignaciones.Asignar;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation.TestHelper;
using NSubstitute;
using static Ascenso.Evaluacion.Application.Tests.Asignaciones.EscenarioDeAsignacion;

namespace Ascenso.Evaluacion.Application.Tests.Asignaciones;

/// <summary>HU-16: comando AsignarEvaluadores (CA-16.1, CA-16.5, FA-5, RD-46 a RD-49, RD-52).</summary>
public class AsignarEvaluadoresTests
{
    private readonly EscenarioDeAsignacion _e = new();

    private AsignarEvaluadoresHandler Handler() => new(
        _e.CatalogoDeCiclos, _e.Ciclos, _e.Postulaciones, _e.Comites, _e.Evaluaciones,
        new ServicioDeAsignacion(), _e.Coordinador, new RelojFijo());

    private AsignarEvaluadores Comando(DateTimeOffset? fecha, params AsignacionSolicitada[] asignaciones) =>
        new(_e.Programa.Valor, _e.CicloId.Valor, fecha, asignaciones);

    private static AsignacionSolicitada Para(PostulacionId postulacion, string? justificacion,
        params MiembroCandidato[] evaluadores) =>
        new(postulacion.Valor, evaluadores.Select(m => m.UsuarioId.Valor).ToList(), justificacion);

    [Fact]
    public async Task CA_16_1_DosEvaluadores_AgregaDosEvaluacionesAsignadas_YDevuelveLaFechaLimite()
    {
        var resultado = await Handler().Handle(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        resultado.EsExito.Should().BeTrue();
        _e.Agregadas.Should().HaveCount(2).And.OnlyContain(ev =>
            ev.PostulacionId == _e.P1 && ev.PostulanteId == _e.Postulante1 && ev.Estado == EstadoEvaluacion.Asignada);
        resultado.Valor.FechaLimiteDeRevision.Should().Be(Limite);
        resultado.Valor.Evaluaciones.Select(ev => ev.EvaluadorId)
            .Should().Equal(_e.Ana.UsuarioId.Valor, _e.Luis.UsuarioId.Valor);
        resultado.Valor.Evaluaciones.Select(ev => ev.EvaluacionId)
            .Should().Equal(_e.Agregadas.Select(ev => ev.Id.Valor));
    }

    [Fact]
    public async Task VariasPostulacionesALaVez_CadaUnaQuedaConDosEvaluacionesAsignadas()
    {
        var resultado = await Handler().Handle(Comando(Limite,
            Para(_e.P1, null, _e.Ana, _e.Luis), Para(_e.P2, null, _e.Ana, _e.Luis)), default);

        resultado.EsExito.Should().BeTrue();
        _e.Agregadas.GroupBy(ev => ev.PostulacionId).Should().HaveCount(2).And.OnlyContain(g => g.Count() == 2);
        _e.Agregadas.Where(ev => ev.PostulacionId == _e.P2).Should().OnlyContain(ev => ev.PostulanteId == _e.Postulante2);
    }

    [Fact]
    public async Task AsignacionEnLote_TodosLosEvaluadorAsignadoCompartenElMismoLoteId()
    {
        var resultado = await Handler().Handle(Comando(Limite,
            Para(_e.P1, null, _e.Ana, _e.Luis), Para(_e.P2, null, _e.Ana, _e.Luis)), default);

        resultado.EsExito.Should().BeTrue();
        var asignaciones = _e.Agregadas
            .SelectMany(ev => ev.EventosPendientes.OfType<EvaluadorAsignado>()).ToList();

        asignaciones.Should().HaveCount(4);
        var lotes = asignaciones.Select(a => a.LoteId).Distinct().ToList();
        lotes.Should().ContainSingle();
        lotes[0].Should().NotBeNull().And.NotBe(Guid.Empty);
    }

    [Fact]
    public async Task CA_16_5_LaPrimeraAsignacion_CongelaLaRubrica_YAbreElPeriodo()
    {
        await Handler().Handle(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        _e.Ciclo!.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
        _e.Ciclo.Periodo.FechaLimite!.Valor.Should().Be(Limite);
        _e.Ciclo.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<RubricaCongelada>();
    }

    [Fact]
    public async Task RD_47_AsignacionPosterior_IgnoraLaFechaEnviada_AunquePasada()
    {
        _e.ConPrimeraAsignacionHecha();

        var resultado = await Handler().Handle(
            Comando(Ahora.AddDays(-3), Para(_e.P2, null, _e.Ana, _e.Luis)), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.FechaLimiteDeRevision.Should().Be(Limite);
        _e.Ciclo!.Periodo.FechaLimite!.Valor.Should().Be(Limite);
    }

    [Fact]
    public async Task RD_47_PrimeraSinFecha_SeRechaza_SinAgregar()
    {
        var resultado = await Handler().Handle(Comando(null, Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        resultado.Error.Should().Be(CicloErrors.FechaLimiteRequerida);
        _e.Agregadas.Should().BeEmpty();
    }

    [Fact]
    public async Task RD_47_PrimeraConFechaPasada_SeRechaza()
    {
        var resultado = await Handler().Handle(
            Comando(Ahora.AddMinutes(-1), Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        resultado.Error.Should().Be(CicloErrors.FechaLimiteNoFutura);
        _e.Agregadas.Should().BeEmpty();
    }

    [Fact]
    public async Task RD_46_CicloDeOtroPrograma_SeRespondeComoNoEncontrado_SinTocarRepositorios()
    {
        var comando = new AsignarEvaluadores(ProgramaId.Nuevo().Valor, _e.CicloId.Valor, Limite,
            new[] { Para(_e.P1, null, _e.Ana, _e.Luis) });

        var resultado = await Handler().Handle(comando, default);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
        await _e.Ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default);
        _e.Agregadas.Should().BeEmpty();
    }

    [Fact]
    public async Task FA_5_CicloSinRubricaGuardada_SeRechazaComoRubricaNoVigente()
    {
        _e.Ciclo = null;

        var resultado = await Handler().Handle(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        resultado.Error.Should().Be(CicloErrors.RubricaNoVigente);
    }

    [Fact]
    public async Task RD_48_PostulacionQueNoEstaEnEvaluacion_RechazaElLote()
    {
        var ajena = PostulacionId.Nuevo();

        var resultado = await Handler().Handle(Comando(Limite,
            Para(_e.P1, null, _e.Ana, _e.Luis), Para(ajena, null, _e.Ana, _e.Luis)), default);

        resultado.Error.Codigo.Should().Be(AsignacionErrors.CodigoPostulacionNoEnEvaluacion);
        resultado.Error.Descripcion.Should().Contain(ajena.ToString());
        _e.Agregadas.Should().BeEmpty();
    }

    [Fact]
    public async Task RD_49_UnaPostulacionInvalida_RechazaTodoElLote_EIndicaCual()
    {
        var resultado = await Handler().Handle(Comando(Limite,
            Para(_e.P1, null, _e.Ana, _e.Luis), Para(_e.P2, null, _e.Marta)), default);

        resultado.Error.Codigo.Should().Be(AsignacionErrors.CodigoJustificacionRequerida);
        resultado.Error.Descripcion.Should().Contain(_e.P2.ToString())
            .And.Contain("Debe justificar la excepción de evaluador único");
        _e.Agregadas.Should().BeEmpty();
    }

    [Fact]
    public async Task CA_16_3_ConJustificacion_AsignaUnSoloEvaluador_YAutorizaLaExcepcion()
    {
        var resultado = await Handler().Handle(
            Comando(Limite, Para(_e.P1, "Comité reducido por licencia de un miembro", _e.Ana)), default);

        resultado.EsExito.Should().BeTrue();
        _e.Agregadas.Should().ContainSingle();
        _e.Ciclo!.Excepciones.Should().ContainSingle().Which.CoordinadorId.Should().Be(_e.Coordinador.Id);
    }

    [Fact]
    public async Task RD_52_LeeLosConflictosDelPostulanteEnElCiclo_YRechazaAlEvaluadorConConflicto()
    {
        _e.Evaluaciones.MiembrosConConflictoCon(_e.Postulante1, _e.CicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId> { _e.Luis.UsuarioId });

        var resultado = await Handler().Handle(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        resultado.Error.Codigo.Should().Be(AsignacionErrors.CodigoEvaluadorNoDisponible);
        await _e.Evaluaciones.Received(1).MiembrosConConflictoCon(_e.Postulante1, _e.CicloId, Arg.Any<CancellationToken>());
        _e.Agregadas.Should().BeEmpty();
    }

    [Fact]
    public async Task ProgramaSinComite_NingunEvaluadorEstaDisponible()
    {
        _e.Comite = null;

        var resultado = await Handler().Handle(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        resultado.Error.Codigo.Should().Be(AsignacionErrors.CodigoEvaluadorNoDisponible);
    }

    [Fact]
    public async Task UsaLasEvaluacionesExistentes_ParaElMinimoYLosDuplicados()
    {
        _e.Existente(_e.P1, _e.Postulante1, _e.Ana, EstadoEvaluacion.Asignada);

        var resultado = await Handler().Handle(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis)), default);

        resultado.EsExito.Should().BeTrue();
        _e.Agregadas.Should().ContainSingle().Which.EvaluadorId.Should().Be(_e.Luis.UsuarioId);
    }

    // ── Validador (forma de la solicitud → 400) ──

    private static readonly AsignarEvaluadoresValidator Validador = new();

    [Fact]
    public void Validador_AceptaUnaSolicitudBienFormada() =>
        Validador.TestValidate(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis))).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validador_RechazaIdsVacios()
    {
        var resultado = Validador.TestValidate(new AsignarEvaluadores(Guid.Empty, Guid.Empty, null,
            new[] { new AsignacionSolicitada(Guid.Empty, new[] { Guid.Empty }, null) }));

        resultado.ShouldHaveValidationErrorFor(c => c.ProgramaId);
        resultado.ShouldHaveValidationErrorFor(c => c.CicloId);
        resultado.Errors.Should().Contain(e => e.PropertyName.Contains("PostulacionId"));
        resultado.Errors.Should().Contain(e => e.PropertyName.Contains("EvaluadorIds"));
    }

    [Fact]
    public void Validador_RechazaSinAsignaciones()
    {
        Validador.TestValidate(Comando(Limite)).ShouldHaveValidationErrorFor(c => c.Asignaciones);
        Validador.TestValidate(new AsignarEvaluadores(_e.Programa.Valor, _e.CicloId.Valor, Limite, null))
            .ShouldHaveValidationErrorFor(c => c.Asignaciones);
    }

    [Fact]
    public void Validador_RechazaPostulacionesRepetidasEnElLote() =>
        Validador.TestValidate(Comando(Limite, Para(_e.P1, null, _e.Ana, _e.Luis), Para(_e.P1, null, _e.Marta)))
            .ShouldHaveValidationErrorFor(c => c.Asignaciones);

    [Fact]
    public void Validador_RechazaListaDeEvaluadoresNula() =>
        Validador.TestValidate(Comando(Limite, new AsignacionSolicitada(_e.P1.Valor, null, null)))
            .Errors.Should().Contain(e => e.PropertyName.Contains("EvaluadorIds"));

    [Fact]
    public void Validador_RechazaJustificacionDeMasDe1000Caracteres() =>
        Validador.TestValidate(Comando(Limite, Para(_e.P1, new string('x', 1001), _e.Ana)))
            .Errors.Should().Contain(e => e.PropertyName.Contains("Justificacion"));
}
