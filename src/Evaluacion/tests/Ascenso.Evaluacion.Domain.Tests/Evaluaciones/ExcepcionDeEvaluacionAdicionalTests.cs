using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-22: excepción acotada de la evaluación adicional con la revisión Cerrada (RD-91) y vencimiento idempotente
/// sin un estado nuevo (FA-4, RD-94).
/// </summary>
public class ExcepcionDeEvaluacionAdicionalTests
{
    private static readonly DateTimeOffset Ahora = CicloDePrueba.Ahora;
    private static readonly DateTimeOffset LimitePropio = Ahora.AddDays(7);

    private readonly CicloDeEvaluacion _ciclo = CicloDePrueba.ConRubricaCongelada();

    private Rubrica Rubrica => _ciclo.Rubrica;
    private PeriodoDeRevision Abierto => _ciclo.Periodo;

    private PeriodoDeRevision Cerrado
    {
        get
        {
            var cerrado = _ciclo.Periodo.Cerrar(Ahora.AddDays(-1));
            return cerrado;
        }
    }

    private Evaluacion Adicional(
        EstadoEvaluacion estado = EstadoEvaluacion.Asignada,
        DateTimeOffset? fechaLimite = null,
        bool declarada = false,
        IReadOnlyList<NotaDeCriterio>? notas = null,
        DateTimeOffset? vencimientoNotificado = null) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), _ciclo.Id, _ciclo.ProgramaId, PostulacionId.Nuevo(),
            UsuarioId.Nuevo(), estado, PostulanteId.Nuevo(),
            declaracion: declarada ? DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)) : null,
            notas: notas, esAdicional: true,
            fechaLimiteAdicional: FechaLimite.Crear(fechaLimite ?? LimitePropio, Ahora.AddDays(-30)).Valor,
            vencimientoNotificadoEn: vencimientoNotificado);

    private Evaluacion Ordinaria(EstadoEvaluacion estado, bool declarada = true) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), _ciclo.Id, _ciclo.ProgramaId, PostulacionId.Nuevo(),
            UsuarioId.Nuevo(), estado, PostulanteId.Nuevo(),
            declaracion: declarada ? DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)) : null);

    private IReadOnlyList<NotaDeCriterio> Completas(params decimal[] puntuaciones) =>
        NotasYPuntajeTests.NotasDe(Rubrica, puntuaciones.Length == 0 ? new[] { 8m, 6m, 10m } : puntuaciones);

    private NotaDeCriterio Parcial(int indice, decimal? puntuacion) =>
        new(Rubrica.Criterios.OrderBy(c => c.Orden).ElementAt(indice).Id, puntuacion, null);

    // ── RD-91: declarar, guardar y enviar con la revisión Cerrada ──

    [Fact]
    public void RD_91_AdicionalVigente_DeclaraGuardaYEnviaConRevisionCerrada()
    {
        var adicional = Adicional();

        adicional.DeclararSinConflicto(Cerrado, Ahora).EsExito.Should().BeTrue();
        adicional.GuardarBorrador(new[] { Parcial(0, 7m) }, Rubrica, Cerrado, Ahora).EsExito.Should().BeTrue();
        adicional.Estado.Should().Be(EstadoEvaluacion.EnBorrador);

        var envio = adicional.Enviar(Completas(), Rubrica, Cerrado, Ahora);

        envio.EsExito.Should().BeTrue();
        adicional.Estado.Should().Be(EstadoEvaluacion.Enviada);
        adicional.Puntaje.Should().NotBeNull();
    }

    [Fact]
    public void RD_91_OrdinariaConRevisionCerrada_SigueRechazandoDeclararGuardarYEnviar()
    {
        var ordinaria = Ordinaria(EstadoEvaluacion.Asignada);

        ordinaria.DeclararSinConflicto(Cerrado, Ahora).Error.Should().Be(EvaluacionErrors.RevisionCerrada);
        ordinaria.GuardarBorrador(Completas(), Rubrica, Cerrado, Ahora).Error
            .Should().Be(EvaluacionErrors.RevisionCerradaParaEvaluar);
        ordinaria.Enviar(Completas(), Rubrica, Cerrado, Ahora).Error
            .Should().Be(EvaluacionErrors.RevisionCerradaParaEvaluar);
        ordinaria.Estado.Should().Be(EstadoEvaluacion.Asignada);
    }

    [Fact]
    public void RD_91_AdicionalVencida_NoCambiaNotasPuntajeNiEstado()
    {
        var notas = new[] { Parcial(0, 5m) };
        var adicional = Adicional(EstadoEvaluacion.EnBorrador, fechaLimite: Ahora.AddDays(-1), declarada: true,
            notas: notas);

        var borrador = adicional.GuardarBorrador(new[] { Parcial(0, 9m) }, Rubrica, Cerrado, Ahora);

        borrador.Error.Should().Be(EvaluacionErrors.AdicionalVencida);
        adicional.Notas.Should().ContainSingle().Which.Puntuacion.Should().Be(5m);
        adicional.Estado.Should().Be(EstadoEvaluacion.EnBorrador);

        var envio = adicional.Enviar(Completas(), Rubrica, Cerrado, Ahora);

        envio.Error.Should().Be(EvaluacionErrors.AdicionalVencida);
        adicional.Notas.Should().ContainSingle().Which.Puntuacion.Should().Be(5m);
        adicional.Puntaje.Should().BeNull();
        adicional.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
    }

    [Fact]
    public void RD_91_AdicionalVencida_NoAdmiteDeclaracion()
    {
        var adicional = Adicional(fechaLimite: Ahora.AddDays(-1));

        adicional.DeclararSinConflicto(Cerrado, Ahora).Error.Should().Be(EvaluacionErrors.AdicionalVencida);
        adicional.Declaracion.Should().BeNull();
    }

    [Fact]
    public void RD_91_AdicionalEnviada_NoAdmiteNuevaDeclaracionNiSeAnula()
    {
        var adicional = Adicional(EstadoEvaluacion.Enviada, declarada: true);

        var conflicto = adicional.DeclararConflicto(
            CausaDeConflicto.Parentesco, Justificacion.Crear("Familiar directo").Valor, Cerrado, Ahora);

        conflicto.Error.Should().Be(EvaluacionErrors.YaEnviada);
        adicional.Estado.Should().Be(EstadoEvaluacion.Enviada);
        adicional.Declaracion!.TieneConflicto.Should().BeFalse();

        adicional.DeclararSinConflicto(Cerrado, Ahora).Error.Should().Be(EvaluacionErrors.YaEnviada);
    }

    [Fact]
    public void RD_93_ConflictoDeclaradoAntesDelEnvio_DejaLaAdicionalAnulada()
    {
        var adicional = Adicional();

        var resultado = adicional.DeclararConflicto(
            CausaDeConflicto.RelacionLaboral, Justificacion.Crear("Compañero de trabajo").Valor, Cerrado, Ahora);

        resultado.EsExito.Should().BeTrue();
        adicional.Estado.Should().Be(EstadoEvaluacion.Anulada);
        adicional.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.Conflicto);
        adicional.EsValida.Should().BeFalse();
    }

    // ── RD-94: vencimiento idempotente ──

    [Fact]
    public void RD_94_RegistrarVencimiento_EmiteUnSoloEventoSinCambiarElEstadoOficial()
    {
        var adicional = Adicional(EstadoEvaluacion.Asignada, fechaLimite: Ahora.AddDays(-1));

        adicional.RegistrarVencimientoAdicional(Ahora).EsExito.Should().BeTrue();

        var evento = adicional.EventosPendientes.OfType<EvaluacionAdicionalVencida>().Should().ContainSingle().Subject;
        evento.EvaluacionId.Should().Be(adicional.Id);
        evento.ProgramaId.Should().Be(_ciclo.ProgramaId);
        evento.CicloId.Should().Be(_ciclo.Id);
        evento.PostulacionId.Should().Be(adicional.PostulacionId);
        evento.EvaluadorId.Should().Be(adicional.EvaluadorId);
        evento.FechaLimite.Should().Be(Ahora.AddDays(-1));
        adicional.VencimientoNotificadoEn.Should().Be(Ahora);
        adicional.Estado.Should().Be(EstadoEvaluacion.Asignada);

        adicional.RegistrarVencimientoAdicional(Ahora.AddHours(1)).EsExito.Should().BeTrue();
        adicional.EventosPendientes.OfType<EvaluacionAdicionalVencida>().Should().ContainSingle();
        adicional.VencimientoNotificadoEn.Should().Be(Ahora);
    }

    [Fact]
    public void RD_94_AdicionalEnviadaAntesDeVencer_NoAvisaVencimiento()
    {
        var adicional = Adicional(EstadoEvaluacion.Enviada, fechaLimite: Ahora.AddDays(-1), declarada: true);

        adicional.RegistrarVencimientoAdicional(Ahora).EsExito.Should().BeTrue();

        adicional.EventosPendientes.OfType<EvaluacionAdicionalVencida>().Should().BeEmpty();
        adicional.VencimientoNotificadoEn.Should().BeNull();
    }

    [Fact]
    public void RD_94_AntesDeLaFechaLimite_NoAvisa()
    {
        var adicional = Adicional(EstadoEvaluacion.Asignada, fechaLimite: Ahora.AddDays(1));

        adicional.RegistrarVencimientoAdicional(Ahora).EsExito.Should().BeTrue();

        adicional.EventosPendientes.OfType<EvaluacionAdicionalVencida>().Should().BeEmpty();
    }

    [Fact]
    public void RD_94_Ordinaria_NoAvisaVencimiento()
    {
        var ordinaria = Ordinaria(EstadoEvaluacion.Asignada);

        ordinaria.RegistrarVencimientoAdicional(Ahora).EsExito.Should().BeTrue();

        ordinaria.EventosPendientes.OfType<EvaluacionAdicionalVencida>().Should().BeEmpty();
        ordinaria.VencimientoNotificadoEn.Should().BeNull();
    }

    [Fact]
    public void RD_94_AdicionalAnulada_NoAvisaVencimiento()
    {
        var anulada = Adicional(EstadoEvaluacion.Anulada, fechaLimite: Ahora.AddDays(-1),
            notas: null, declarada: false);

        anulada.RegistrarVencimientoAdicional(Ahora).EsExito.Should().BeTrue();

        anulada.EventosPendientes.OfType<EvaluacionAdicionalVencida>().Should().BeEmpty();
    }
}
