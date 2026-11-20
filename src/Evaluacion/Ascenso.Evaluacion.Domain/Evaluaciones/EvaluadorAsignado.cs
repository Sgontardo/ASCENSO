using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Se asignó una postulación a un evaluador (HU-16 paso 7). Comunicaciones (Área 6) notifica al evaluador la
/// postulación y la fecha límite de revisión; la bitácora lo registra con el Coordinador como actor.
/// </summary>
public sealed record EvaluadorAsignado(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    CicloId CicloId,
    PostulacionId PostulacionId,
    UsuarioId EvaluadorId,
    DateTimeOffset FechaLimite,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
