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
}
