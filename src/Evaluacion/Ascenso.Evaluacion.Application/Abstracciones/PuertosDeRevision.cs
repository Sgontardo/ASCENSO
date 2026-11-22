using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>Nota de un criterio proyectada para lecturas de revisión y puntuaciones cruzadas (HU-19).</summary>
public sealed record NotaEnRevision(CriterioId CriterioId, decimal? Puntuacion, string? Comentario);

/// <summary>
/// Proyección plana de una evaluación del ciclo, usada por el cierre, el avance, la alerta de vencimiento y
/// las puntuaciones del comité (HU-19).
/// </summary>
public sealed record EvaluacionEnRevision(
    EvaluacionId EvaluacionId,
    PostulacionId PostulacionId,
    UsuarioId EvaluadorId,
    EstadoEvaluacion Estado,
    decimal? Puntaje,
    IReadOnlyList<NotaEnRevision> Notas);

/// <summary>Lado de lectura de la revisión del ciclo (CQRS, AsNoTracking).</summary>
public interface ILecturaDeRevision
{
    Task<IReadOnlyList<EvaluacionEnRevision>> EvaluacionesDelCiclo(CicloId cicloId, CancellationToken ct = default);
}
