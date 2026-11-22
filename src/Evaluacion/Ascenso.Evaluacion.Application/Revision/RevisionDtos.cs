namespace Ascenso.Evaluacion.Application.Revision;

/// <summary>Nota de un criterio con el nombre del criterio resuelto desde la rúbrica del ciclo (HU-19).</summary>
public sealed record NotaConCriterioDto(string Criterio, decimal? Puntuacion, string? Comentario);

/// <summary>Evaluación Enviada visible tras el cierre de la revisión (HU-19, CA-19.3, RD-75, RD-76).</summary>
public sealed record EvaluacionDelComiteDto(
    string Evaluador,
    decimal? Puntaje,
    IReadOnlyList<NotaConCriterioDto> Notas,
    bool EsPropia = false);

/// <summary>
/// Avance de una postulación En evaluación en la vista del Coordinador (HU-19, CA-19.6, FA-2, RD-73, RD-76).
/// <see cref="Evaluaciones"/> es null mientras el periodo siga abierto.
/// </summary>
public sealed record AvanceDePostulacionDto(
    Guid PostulacionId,
    string NombreDelPostulante,
    int Asignadas,
    int EnBorrador,
    int Enviadas,
    int Anuladas,
    int Minimo,
    bool RequiereReasignacion,
    bool SinEvaluaciones,
    IReadOnlyList<string> EvaluadoresPendientes,
    IReadOnlyList<EvaluacionDelComiteDto>? Evaluaciones);

/// <summary>Avance de revisión del ciclo consultado por el Coordinador (HU-19, CA-19.6, RD-76).</summary>
public sealed record AvanceDeRevisionDto(
    Guid CicloId,
    string EstadoPeriodo,
    DateTimeOffset? FechaLimiteDeRevision,
    bool RevisionCerrada,
    int Pendientes,
    bool PuedeCerrarse,
    IReadOnlyList<AvanceDePostulacionDto> Postulaciones);

/// <summary>Resultado del cierre del periodo de revisión (HU-19, CA-19.1).</summary>
public sealed record PeriodoCerradoDto(Guid CicloId, DateTimeOffset CerradoEn, int EvaluadoresNotificados);

/// <summary>Puntuaciones del comité de una postulación visibles para un evaluador tras el cierre (HU-19, CA-19.3).</summary>
public sealed record PuntuacionesDelComiteDto(
    Guid EvaluacionId,
    Guid PostulacionId,
    IReadOnlyList<EvaluacionDelComiteDto> Evaluaciones);
