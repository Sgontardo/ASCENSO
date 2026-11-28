using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>
/// Puerto de salida hacia Identidad y Acceso (Área 7, D-A2-08): los conflictos permanentes del Coordinador con el
/// postulante, que sobreviven entre ciclos (HU-22 RD-93). Es la única fuente de esta consulta: no se guarda una
/// proyección local ni se reutiliza el puerto de conflictos de evaluadores, cuyo alcance es por ciclo.
/// </summary>
public interface IConflictosDelCoordinador
{
    /// <summary>
    /// Los conflictos del Coordinador con el postulante. Un fallo del Área 7 se devuelve como error para que la
    /// operación se niegue (fallo cerrado): la ausencia de configuración nunca significa "sin conflicto".
    /// </summary>
    Task<Result<ConflictosDelDecisor>> Obtener(
        UsuarioId coordinadorId, PostulanteId postulanteId, CancellationToken ct = default);
}
