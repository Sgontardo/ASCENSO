namespace Ascenso.Evaluacion.Application.Rankings.Discrepancias;

/// <summary>Nota de un criterio de una evaluación Enviada tal como la consulta el Coordinador (HU-22 paso 1).</summary>
public sealed record NotaDeLaDiscrepanciaDto(Guid CriterioId, decimal? Puntuacion, string? Comentario);

/// <summary>Una evaluación Enviada de la postulación En discrepancia, con su evaluador y su puntaje (HU-22 paso 1).</summary>
public sealed record EvaluacionDeLaDiscrepanciaDto(
    Guid EvaluacionId,
    Guid EvaluadorId,
    string NombreDelEvaluador,
    decimal Puntaje,
    IReadOnlyList<NotaDeLaDiscrepanciaDto> Notas);

/// <summary>Miembro del comité que puede recibir la evaluación adicional (HU-22 FA-3).</summary>
public sealed record MiembroElegibleDto(Guid UsuarioId, string Nombre);

/// <summary>
/// Acciones de resolución disponibles para el Coordinador (HU-22 paso 1, FA-1, FA-3). Sin miembros elegibles se
/// ofrece solo la decisión justificada o incorporar un miembro con HU-14.
/// </summary>
public sealed record AccionesDeResolucionDto(
    bool PedirEvaluacionAdicional,
    bool ConfirmarPuntaje,
    bool IncorporarMiembro);

/// <summary>
/// Detalle de la discrepancia de una postulación: evaluaciones Enviadas, consolidado, diferencia y umbral, la
/// adicional vigente, los miembros elegibles y las acciones permitidas (HU-22 paso 1, CA-22.1, FA-3).
/// </summary>
public sealed record DiscrepanciaDto(
    Guid ProgramaId,
    Guid CicloId,
    Guid PostulacionId,
    string NombreDelPostulante,
    string EstadoRanking,
    decimal PuntajeConsolidado,
    decimal? Diferencia,
    decimal? Umbral,
    bool EnDiscrepancia,
    string? FormaDeResolucion,
    IReadOnlyList<EvaluacionDeLaDiscrepanciaDto> Evaluaciones,
    Guid? EvaluacionAdicionalVigenteId,
    DateTimeOffset? FechaLimiteAdicionalVigente,
    IReadOnlyList<MiembroElegibleDto> MiembrosElegibles,
    AccionesDeResolucionDto Acciones);

/// <summary>Evaluación adicional creada por el Coordinador (HU-22 pasos 2 y 3).</summary>
public sealed record EvaluacionAdicionalSolicitadaDto(
    Guid EvaluacionId,
    Guid PostulacionId,
    Guid EvaluadorId,
    string Estado,
    DateTimeOffset FechaLimite,
    DateTimeOffset AsignadaEn);

/// <summary>Discrepancia resuelta sin tocar el consolidado ni las evaluaciones (HU-22 FA-1, CA-22.2).</summary>
public sealed record DiscrepanciaResueltaDto(
    Guid PostulacionId,
    string Forma,
    string? Justificacion,
    decimal PuntajeConsolidado,
    decimal? Diferencia,
    DateTimeOffset ResueltaEn);
