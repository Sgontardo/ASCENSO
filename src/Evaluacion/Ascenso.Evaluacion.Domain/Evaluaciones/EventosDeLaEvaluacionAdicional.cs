using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// El Coordinador solicitó una evaluación adicional a un miembro del comité, con una fecha límite propia
/// (HU-22 pasos 2 y 3). Comunicaciones (Área 6) avisa al miembro con esa fecha; la bitácora la registra con el
/// Coordinador como actor. No abre ni altera el periodo de revisión (RD-91).
/// </summary>
public sealed record EvaluacionAdicionalSolicitada(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    CicloId CicloId,
    PostulacionId PostulacionId,
    UsuarioId EvaluadorId,
    DateTimeOffset FechaLimite,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// Una evaluación adicional no fue enviada al vencer su fecha límite propia (HU-22 FA-4, RF-26, RD-94). Se registra
/// una sola vez por evaluación, con actor Sistema; Comunicaciones alerta al Coordinador responsable para que solicite
/// otra adicional o confirme el puntaje. No cambia el estado de la evaluación ni reabre la revisión.
/// </summary>
public sealed record EvaluacionAdicionalVencida(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    CicloId CicloId,
    PostulacionId PostulacionId,
    UsuarioId EvaluadorId,
    DateTimeOffset FechaLimite,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
