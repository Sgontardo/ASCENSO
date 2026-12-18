using Ascenso.GestionDeBecas.Domain.Comun;
namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public record HechoDePermanencia(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId, Guid PeriodoAcademicoId,
    string Periodo, Guid CoordinadorId, Guid EvaluacionId, Guid ReporteId, Guid? PropuestaId, string? Consecuencia,
    Incumplimiento[] CondicionesIncumplidas, bool Incidencia, bool Discrepancia, DateTimeOffset Instante);
public abstract record EventoDePermanencia(Guid AgregadoId, ContextoDeDecision Decision, HechoDePermanencia Contenido)
    : EventoDeDominio(Decision.Instante), IEventoConDecision;
public record PermanenciaCumplida(Guid AgregadoId, ContextoDeDecision Decision, HechoDePermanencia Contenido)
    : EventoDePermanencia(AgregadoId, Decision, Contenido);
public record PermanenciaIncumplida(Guid AgregadoId, ContextoDeDecision Decision, HechoDePermanencia Contenido)
    : EventoDePermanencia(AgregadoId, Decision, Contenido);
public record LlamadoDeAtencionRegistrado(Guid AgregadoId, ContextoDeDecision Decision, HechoDePermanencia Contenido)
    : EventoDePermanencia(AgregadoId, Decision, Contenido);
