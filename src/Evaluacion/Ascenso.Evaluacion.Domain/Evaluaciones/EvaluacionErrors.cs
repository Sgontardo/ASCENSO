using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>Errores esperados del negocio de una evaluación (D-A2-02).</summary>
public static class EvaluacionErrors
{
    public static readonly Error TransicionNoPermitida = new(
        "Evaluacion.TransicionNoPermitida",
        "La evaluación no admite ese cambio en su estado actual.");

    /// <summary>
    /// RD-56: no existe o es de otro evaluador; no se distingue para no revelar evaluaciones ajenas.
    /// El código termina en "NoEncontrado" para que la API responda 404.
    /// </summary>
    public static readonly Error NoEncontrado = new(
        "Evaluacion.NoEncontrado",
        "La evaluación no se encontró.");

    /// <summary>RD-58: una evaluación Anulada no admite declaraciones ni da acceso al expediente.</summary>
    public static readonly Error Anulada = new(
        "Evaluacion.Anulada",
        "La evaluación está anulada.");

    /// <summary>HU-17 FA-5: con la revisión del ciclo cerrada no se registran declaraciones.</summary>
    public static readonly Error RevisionCerrada = new(
        "Evaluacion.RevisionCerrada",
        "La revisión del ciclo está cerrada: ya no se pueden registrar declaraciones; informe al Coordinador por mensajería.");

    /// <summary>HU-17 FA-3, RD-59: la explicación del conflicto es obligatoria para cualquier causa.</summary>
    public static readonly Error ExplicacionRequerida = new(
        "Evaluacion.ExplicacionRequerida",
        "Debe explicar el conflicto de interés.");

    /// <summary>El Área 1 no tiene el expediente de la postulación (respuesta 404 del puerto de expedientes).</summary>
    public static readonly Error ExpedienteNoEncontrado = new(
        "Expediente.NoEncontrado",
        "No se encontró el expediente de la postulación.");

    /// <summary>CA-17.1: el expediente y la rúbrica se muestran solo después de declarar sin conflicto.</summary>
    public static readonly Error DeclaracionPendiente = new(
        "Evaluacion.DeclaracionPendiente",
        "Debe declarar si tiene conflicto de interés con el postulante antes de ver el expediente.");
}
