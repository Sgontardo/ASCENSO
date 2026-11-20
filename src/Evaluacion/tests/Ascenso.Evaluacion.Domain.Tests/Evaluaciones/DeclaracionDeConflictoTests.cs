using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-17: declaración de conflicto de interés antes de evaluar (CA-17.1 a CA-17.4, FA-1, FA-2, FA-5;
/// RN-02, RD-07, RD-57, RD-58, RD-61, RD-62).
/// </summary>
public class DeclaracionDeConflictoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly Justificacion Explicacion = Justificacion.Crear("Es mi sobrino").Valor;

    private static PeriodoDeRevision Abierto(int diasHastaElLimite = 15) =>
        PeriodoDeRevision.NoIniciado().Abrir(FechaLimite.Crear(Ahora.AddDays(diasHastaElLimite), Ahora.AddDays(-30)).Valor);

    private static PeriodoDeRevision Cerrado() => Abierto().Cerrar(Ahora.AddDays(-1));

    private static Evaluacion EnEstado(EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null,
        DeclaracionDeConflicto? declaracion = null) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(),
            UsuarioId.Nuevo(), estado, PostulanteId.Nuevo(), motivo, declaracion);

    // ── Value Object ──

    [Fact]
    public void DeclaracionSinConflicto_NoTieneCausaNiExplicacion()
    {
        var declaracion = DeclaracionDeConflicto.SinConflicto(Ahora);

        declaracion.TieneConflicto.Should().BeFalse();
        declaracion.Causa.Should().BeNull();
        declaracion.Explicacion.Should().BeNull();
        declaracion.DeclaradaEn.Should().Be(Ahora);
    }

    [Fact]
    public void DeclaracionConConflicto_LlevaCausaYExplicacion()
    {
        var declaracion = DeclaracionDeConflicto.ConConflicto(CausaDeConflicto.Parentesco, Explicacion, Ahora);

        declaracion.TieneConflicto.Should().BeTrue();
        declaracion.Causa.Should().Be(CausaDeConflicto.Parentesco);
        declaracion.Explicacion.Should().Be(Explicacion);
    }

    // ── Sin conflicto ──

    [Fact]
    public void CA_17_1_AsignadaSinDeclaracion_NoPuedeVerElExpediente()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        evaluacion.Declaracion.Should().BeNull();
        evaluacion.PuedeVerExpediente.Should().BeFalse();
    }

    [Fact]
    public void CA_17_2_DeclararSinConflicto_PermiteVerElExpediente_YRegistraElEvento()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        var resultado = evaluacion.DeclararSinConflicto(Abierto(), Ahora);

        resultado.EsExito.Should().BeTrue();
        evaluacion.PuedeVerExpediente.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Asignada);
        evaluacion.Declaracion.Should().Be(DeclaracionDeConflicto.SinConflicto(Ahora));
        var evento = evaluacion.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DeclaracionSinConflictoRegistrada>().Subject;
        evento.Should().BeEquivalentTo(new
        {
            EvaluacionId = evaluacion.Id, evaluacion.ProgramaId, evaluacion.CicloId, evaluacion.PostulacionId,
            evaluacion.EvaluadorId, OcurridoEn = Ahora
        });
    }

    [Fact]
    public void RD_57_DeclararSinConflictoDosVeces_ConservaLaFecha_YNoRegistraOtroEvento()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);
        evaluacion.DeclararSinConflicto(Abierto(), Ahora);
        evaluacion.LimpiarEventos();

        var resultado = evaluacion.DeclararSinConflicto(Abierto(), Ahora.AddHours(2));

        resultado.EsExito.Should().BeTrue();
        evaluacion.Declaracion!.DeclaradaEn.Should().Be(Ahora);
        evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(MotivoDeAnulacion.Conflicto)]
    [InlineData(MotivoDeAnulacion.MiembroDesactivado)]
    public void RD_58_DeclararSinConflictoSobreUnaAnulada_SeRechaza(MotivoDeAnulacion motivo)
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Anulada, motivo);

        var resultado = evaluacion.DeclararSinConflicto(Abierto(), Ahora);

        resultado.Error.Should().Be(EvaluacionErrors.Anulada);
        evaluacion.Declaracion.Should().BeNull();
        evaluacion.PuedeVerExpediente.Should().BeFalse();
        evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_5_DeclararSinConflictoConLaRevisionCerrada_SeRechaza()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        var resultado = evaluacion.DeclararSinConflicto(Cerrado(), Ahora);

        resultado.Error.Should().Be(EvaluacionErrors.RevisionCerrada);
        resultado.Error.Descripcion.Should().Contain("informe al Coordinador");
        evaluacion.Declaracion.Should().BeNull();
        evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_62_ConLaFechaLimiteVencidaPeroElPeriodoAbierto_SePuedeDeclarar()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);
        var periodoConLimiteVencido = Abierto(diasHastaElLimite: -2);

        evaluacion.DeclararSinConflicto(periodoConLimiteVencido, Ahora).EsExito.Should().BeTrue();

        evaluacion.PuedeVerExpediente.Should().BeTrue();
    }

    // ── Con conflicto ──

    [Fact]
    public void CA_17_3_DeclararConflictoPorParentesco_AnulaLaEvaluacion_SinAccesoAlExpediente()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        var resultado = evaluacion.DeclararConflicto(CausaDeConflicto.Parentesco, Explicacion, Abierto(), Ahora);

        resultado.EsExito.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Anulada);
        evaluacion.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.Conflicto);
        evaluacion.AnuladaEn.Should().Be(Ahora);
        evaluacion.EsValida.Should().BeFalse();
        evaluacion.PuedeVerExpediente.Should().BeFalse();
        evaluacion.Declaracion.Should().Be(DeclaracionDeConflicto.ConConflicto(CausaDeConflicto.Parentesco, Explicacion, Ahora));
    }

    [Fact]
    public void CA_17_3_DeclararConflicto_RegistraElConflictoParaAuditoria_YLaAnulacionSinLaExplicacion()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        evaluacion.DeclararConflicto(CausaDeConflicto.Parentesco, Explicacion, Abierto(), Ahora);

        evaluacion.EventosPendientes.Should().HaveCount(2);
        var conflicto = evaluacion.EventosPendientes.OfType<ConflictoDeInteresDeclarado>().Single();
        conflicto.Should().BeEquivalentTo(new
        {
            EvaluacionId = evaluacion.Id, evaluacion.ProgramaId, evaluacion.CicloId, evaluacion.PostulacionId,
            evaluacion.PostulanteId, evaluacion.EvaluadorId, Causa = CausaDeConflicto.Parentesco,
            Explicacion = "Es mi sobrino", OcurridoEn = Ahora
        });
        var anulada = evaluacion.EventosPendientes.OfType<EvaluacionAnulada>().Single();
        anulada.Motivo.Should().Be(MotivoDeAnulacion.Conflicto);
        anulada.PostulacionId.Should().Be(evaluacion.PostulacionId);
        typeof(EvaluacionAnulada).GetProperties().Select(p => p.Name)
            .Should().NotContain(new[] { "Explicacion", "Causa" }, "la alerta al Coordinador no lleva la explicación (RD-61)");
    }

    [Fact]
    public void FA_2_ConflictoDescubiertoEnBorrador_TrasDeclararSinConflicto_AnulaLaEvaluacion()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.EnBorrador, declaracion: DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)));

        var resultado = evaluacion.DeclararConflicto(CausaDeConflicto.RelacionLaboral, Explicacion, Abierto(), Ahora);

        resultado.EsExito.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Anulada);
        evaluacion.Declaracion!.TieneConflicto.Should().BeTrue();
        evaluacion.EventosPendientes.OfType<ConflictoDeInteresDeclarado>().Should().ContainSingle();
    }

    [Fact]
    public void CA_17_4_ConflictoTrasEnviar_AnulaLaEvaluacion_YDejaDeSerValida()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Enviada, declaracion: DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-2)));

        var resultado = evaluacion.DeclararConflicto(CausaDeConflicto.RelacionAcademica, Explicacion, Abierto(), Ahora);

        resultado.EsExito.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Anulada);
        evaluacion.EsValida.Should().BeFalse("una Anulada no cuenta para el mínimo ni el consolidado (RD-07)");
    }

    [Theory]
    [InlineData(MotivoDeAnulacion.Conflicto)]
    [InlineData(MotivoDeAnulacion.MiembroDesactivado)]
    public void RD_58_DeclararConflictoSobreUnaAnulada_SeRechaza_SinEventos(MotivoDeAnulacion motivo)
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Anulada, motivo);

        var resultado = evaluacion.DeclararConflicto(CausaDeConflicto.Otra, Explicacion, Abierto(), Ahora);

        resultado.Error.Should().Be(EvaluacionErrors.Anulada);
        evaluacion.MotivoDeAnulacion.Should().Be(motivo);
        evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_5_DeclararConflictoConLaRevisionCerrada_SeRechaza()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Enviada, declaracion: DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-5)));

        var resultado = evaluacion.DeclararConflicto(CausaDeConflicto.Parentesco, Explicacion, Cerrado(), Ahora);

        resultado.Error.Should().Be(EvaluacionErrors.RevisionCerrada);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Enviada);
        evaluacion.EventosPendientes.Should().BeEmpty();
    }
}
