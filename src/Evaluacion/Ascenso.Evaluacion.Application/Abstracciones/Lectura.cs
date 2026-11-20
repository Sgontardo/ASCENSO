using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Evaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>
/// Lado de lectura (CQRS): proyecciones directas a DTOs, sin cargar agregados ni abrir transacciones.
/// </summary>
public interface ILecturaDelComite
{
    /// <summary>El comité del programa, con activos primero y la jefatura marcada; null si aún no existe.</summary>
    Task<ComiteDto?> ObtenerComite(ProgramaId programaId, CancellationToken ct = default);
}

public interface ILecturaDeEvaluaciones
{
    /// <summary>Evaluaciones Anuladas del programa cuya postulación necesita otro evaluador (HU-14 FA-3, HU-16).</summary>
    Task<IReadOnlyList<EvaluacionPorReasignarDto>> QueRequierenReasignacion(
        ProgramaId programaId, CancellationToken ct = default);

    /// <summary>Evaluaciones no Anuladas del evaluador en todos sus programas (bandeja del evaluador, RD-60).</summary>
    Task<IReadOnlyList<EvaluacionDelEvaluador>> DelEvaluador(UsuarioId evaluadorId, CancellationToken ct = default);

    /// <summary>Una evaluación del evaluador en cualquier estado, o null si no existe o es de otro (RD-56).</summary>
    Task<EvaluacionDelEvaluador?> UnaDelEvaluador(
        UsuarioId evaluadorId, EvaluacionId evaluacionId, CancellationToken ct = default);

    /// <summary>
    /// Las notas y el puntaje de una evaluación del evaluador, o null si no existe o es de otro (HU-18, RD-56). Nunca
    /// devuelve notas ajenas (RN-08, RD-69).
    /// </summary>
    Task<NotasDeMiEvaluacionDto?> NotasDe(
        UsuarioId evaluadorId, EvaluacionId evaluacionId, CancellationToken ct = default);
}
