using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>
/// Postulación del Área 1 en estado En evaluación, tal como la necesita este contexto (03: "algo que se evalúa").
/// La traduce el adaptador del puerto <see cref="ICatalogoDePostulaciones"/>.
/// </summary>
public sealed record PostulacionEnEvaluacion(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    CicloId CicloId,
    ProgramaId ProgramaId,
    string NombreDelPostulante,
    DateTimeOffset RecibidaEn,
    string Universidad = "",
    string Carrera = "",
    string Identificacion = "",
    Guid? UniversidadId = null,
    Guid? CarreraId = null);

/// <summary>
/// Puerto de salida hacia el contexto de Postulaciones (Área 1), con capa anticorrupción (D-A2-08, decisión 36 de 18).
/// </summary>
public interface ICatalogoDePostulaciones
{
    /// <summary>Las postulaciones En evaluación del ciclo (RD-48). Vacía si no hay ninguna.</summary>
    Task<IReadOnlyList<PostulacionEnEvaluacion>> ObtenerEnEvaluacion(CicloId cicloId, CancellationToken ct = default);
}

/// <summary>Evaluaciones válidas y Anuladas de una postulación (HU-16 paso 3, RD-07).</summary>
public sealed record ConteoDeEvaluaciones(int Validas, int Anuladas);

/// <summary>Estado del ciclo que muestra la bandeja de asignación (HU-16 pasos 1 y 2).</summary>
public sealed record CicloEnAsignacion(
    string EstadoRubrica,
    string EstadoPeriodo,
    DateTimeOffset? FechaLimiteDeRevision,
    IReadOnlySet<PostulacionId> ConExcepcion);

/// <summary>Lado de lectura de la asignación (CQRS): proyecciones directas, sin cargar agregados.</summary>
public interface ILecturaDeAsignaciones
{
    /// <summary>Rúbrica, periodo y excepciones del ciclo; null si el ciclo aún no tiene ciclo de evaluación.</summary>
    Task<CicloEnAsignacion?> ObtenerCiclo(CicloId cicloId, CancellationToken ct = default);

    /// <summary>Conteo por postulación de las evaluaciones del ciclo; las postulaciones sin evaluaciones no aparecen.</summary>
    Task<IReadOnlyDictionary<PostulacionId, ConteoDeEvaluaciones>> ContarPorPostulacion(
        CicloId cicloId, CancellationToken ct = default);
}
