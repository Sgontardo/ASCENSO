using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>Errores esperados del negocio de una evaluación (D-A2-02).</summary>
public static class EvaluacionErrors
{
    public static readonly Error TransicionNoPermitida = new(
        "Evaluacion.TransicionNoPermitida",
        "La evaluación no admite ese cambio en su estado actual.");
}
