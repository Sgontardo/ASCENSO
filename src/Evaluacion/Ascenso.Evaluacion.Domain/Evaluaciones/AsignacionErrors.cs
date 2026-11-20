using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>Errores esperados de la asignación de evaluadores (HU-16, D-A2-02).</summary>
public static class AsignacionErrors
{
    public const string CodigoJustificacionRequerida = "Asignacion.JustificacionRequerida";
    public const string CodigoSinEvaluadores = "Asignacion.SinEvaluadores";
    public const string CodigoEvaluadorNoDisponible = "Asignacion.EvaluadorNoDisponible";
    public const string CodigoPostulacionNoEnEvaluacion = "Asignacion.PostulacionNoEnEvaluacion";

    /// <summary>HU-16 FA-2, CA-16.2: la postulación quedaría con una sola evaluación válida y no hay justificación.</summary>
    public static readonly Error JustificacionRequerida = new(
        CodigoJustificacionRequerida,
        "Debe justificar la excepción de evaluador único");

    /// <summary>Se seleccionó una postulación sin ningún evaluador nuevo (RD-53).</summary>
    public static readonly Error SinEvaluadores = new(
        CodigoSinEvaluadores,
        "Debe elegir al menos un evaluador para la postulación.");

    /// <summary>RD-51: el evaluador no es miembro activo del comité o tiene conflicto con el postulante.</summary>
    public static Error EvaluadorNoDisponible(UsuarioId evaluadorId) => new(
        CodigoEvaluadorNoDisponible,
        $"El evaluador {evaluadorId} no está disponible: no es miembro activo del comité o tiene conflicto con el postulante.");

    /// <summary>RD-48: la postulación no es del ciclo o no está En evaluación.</summary>
    public static Error PostulacionNoEnEvaluacion(PostulacionId postulacionId) => new(
        CodigoPostulacionNoEnEvaluacion,
        $"La postulación {postulacionId} no está En evaluación en este ciclo.");

    /// <summary>RD-49: identifica la postulación del lote que falló, conservando el código del error original.</summary>
    public static Error EnPostulacion(PostulacionId postulacionId, Error error) => new(
        error.Codigo,
        $"Postulación {postulacionId}: {error.Descripcion}");
}
