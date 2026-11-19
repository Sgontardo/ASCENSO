using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Evaluaciones;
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
}
