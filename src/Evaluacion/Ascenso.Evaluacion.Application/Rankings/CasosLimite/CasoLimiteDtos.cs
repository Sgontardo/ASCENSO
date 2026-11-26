using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Rankings.CasosLimite;

/// <summary>Nota de un criterio de una evaluación Enviada de una postulación del caso límite (HU-23 paso 2).</summary>
public sealed record NotaDelCasoLimiteDto(Guid CriterioId, decimal? Puntuacion, string? Comentario);

/// <summary>Evaluación Enviada con comentarios de una postulación involucrada (HU-23 CA-23.1).</summary>
public sealed record EvaluacionDelCasoLimiteDto(
    Guid EvaluacionId,
    Guid EvaluadorId,
    string NombreDelEvaluador,
    decimal Puntaje,
    IReadOnlyList<NotaDelCasoLimiteDto> Notas);

/// <summary>
/// Postulación mostrada en el detalle de un caso límite: puntaje consolidado, monto estimado, evaluaciones
/// Enviadas y si su monto cabe en el presupuesto restante (HU-23 FA-1).
/// </summary>
public sealed record PostulacionDelCasoLimiteDto(
    Guid PostulacionId,
    Guid PostulanteId,
    string NombreDelPostulante,
    decimal PuntajeConsolidado,
    decimal MontoEstimado,
    IReadOnlyList<EvaluacionDelCasoLimiteDto> Evaluaciones,
    bool CabeEnPresupuestoRestante);

/// <summary>Decisión final ya registrada sobre un caso límite resuelto (HU-23 CA-23.6).</summary>
public sealed record ResolucionDeCasoLimiteDto(
    Guid DecisorId,
    string Rol,
    IReadOnlyList<Guid> Seleccionadas,
    IReadOnlyDictionary<Guid, string> Justificaciones,
    string? JustificacionGeneral,
    DateTimeOffset ResueltoEn)
{
    public static ResolucionDeCasoLimiteDto Desde(ResolucionDeCasoLimite resolucion) => new(
        resolucion.DecisorId.Valor,
        resolucion.Rol.ToString(),
        resolucion.Seleccionadas.Select(id => id.Valor).ToList(),
        resolucion.JustificacionesPorPostulacion.ToDictionary(j => j.Key.Valor, j => j.Value),
        resolucion.JustificacionGeneral,
        resolucion.ResueltoEn);
}

/// <summary>
/// Detalle del caso límite para el Coordinador responsable o la Jefatura activa (HU-23 paso 2, FA-1, FA-4):
/// involucradas con evaluaciones y monto, cupos en disputa, presupuesto restante y candidatas posteriores que
/// caben en el presupuesto.
/// </summary>
public sealed record CasoLimiteDetalleDto(
    Guid ProgramaId,
    Guid CicloId,
    Guid CasoLimiteId,
    string Tipo,
    int? CuposEnDisputa,
    decimal? PresupuestoRestante,
    bool Resuelto,
    bool BloqueaEmision,
    IReadOnlyList<PostulacionDelCasoLimiteDto> Involucradas,
    IReadOnlyList<PostulacionDelCasoLimiteDto> CandidatasQueCaben,
    ResolucionDeCasoLimiteDto? Resolucion);
