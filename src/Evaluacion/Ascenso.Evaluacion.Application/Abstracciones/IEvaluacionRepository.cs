using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Abstracciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>Repositorio del agregado Evaluacion: devuelve agregados completos, con métodos del negocio.</summary>
public interface IEvaluacionRepository
{
    /// <summary>
    /// Evaluaciones Asignadas o En borrador del miembro en el programa indicado (HU-14 FA-3, RD-39).
    /// Las Enviadas y Anuladas no se devuelven.
    /// </summary>
    Task<IReadOnlyList<Evaluacion>> ObtenerPendientesDelMiembro(
        UsuarioId miembroId, ProgramaId programaId, CancellationToken ct = default);

    /// <summary>
    /// Evaluaciones Asignadas o En borrador del evaluador en todos los programas (CA-75.5). Las Enviadas y
    /// Anuladas no se devuelven.
    /// </summary>
    Task<IReadOnlyList<Evaluacion>> ObtenerPendientesDelEvaluador(
        UsuarioId evaluadorId, CancellationToken ct = default);

    /// <summary>La evaluación completa, o null si no existe (HU-17).</summary>
    Task<Evaluacion?> ObtenerPorId(EvaluacionId evaluacionId, CancellationToken ct = default);

    /// <summary>
    /// La evaluación completa, tomada con <c>SELECT … FOR UPDATE</c> hasta el fin de la transacción: dos comandos sobre
    /// la misma evaluación se serializan y el segundo ve lo que dejó el primero (HU-18 FA-5, RD-70, decisión 58 de 18).
    /// </summary>
    Task<Evaluacion?> ObtenerParaModificar(EvaluacionId evaluacionId, CancellationToken ct = default);

    /// <summary>Todas las evaluaciones (en cualquier estado) de las postulaciones indicadas (HU-16, RD-07, RD-50).</summary>
    Task<IReadOnlyList<Evaluacion>> ObtenerDeLasPostulaciones(
        IReadOnlyCollection<PostulacionId> postulaciones, CancellationToken ct = default);

    /// <summary>
    /// Evaluadores que declararon conflicto con el postulante en el ciclo: sus evaluaciones del postulante quedaron
    /// Anuladas por conflicto (HU-17, CA-17.5, RD-52).
    /// </summary>
    Task<IReadOnlySet<UsuarioId>> MiembrosConConflictoCon(
        PostulanteId postulanteId, CicloId cicloId, CancellationToken ct = default);

    /// <summary>Registra una evaluación nueva; se guarda al confirmar la unidad de trabajo.</summary>
    void Agregar(Evaluacion evaluacion);

    /// <summary>
    /// Evaluaciones adicionales Asignadas o En borrador con la fecha límite propia vencida (&lt;= ahora) y sin
    /// alerta previa, tomadas con <c>SELECT … FOR UPDATE</c> para avisar una sola vez (HU-22 FA-4, RD-94).
    /// </summary>
    Task<IReadOnlyList<Evaluacion>> AdicionalesVencidasSinAlerta(
        DateTimeOffset ahora, CancellationToken ct = default);
}
