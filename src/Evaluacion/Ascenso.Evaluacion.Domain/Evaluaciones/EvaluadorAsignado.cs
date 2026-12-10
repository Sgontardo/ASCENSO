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
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn)
{
    /// <summary>
    /// Identificador del lote de asignación (HU-16, HU-64, RF-07, RF-29). Comunicaciones agrupa con él los avisos
    /// del comité sin depender de ventanas de tiempo. Es aditivo: los eventos históricos quedan con <c>null</c>.
    /// </summary>
    public Guid? LoteId { get; init; }
}
