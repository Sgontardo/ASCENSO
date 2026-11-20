namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Estados de una evaluación (término del equipo, 18-decisiones-y-supuestos.md, supuesto 7):
/// Asignada → En borrador → Enviada, y Anulada por conflicto o desactivación del miembro.
/// </summary>
public enum EstadoEvaluacion
{
    Asignada = 1,
    EnBorrador = 2,
    Enviada = 3,
    Anulada = 4
}

/// <summary>Por qué se anuló una evaluación. En ambos casos la postulación requiere reasignación (HU-16).</summary>
public enum MotivoDeAnulacion
{
    /// <summary>El evaluador declaró conflicto de interés (HU-17).</summary>
    Conflicto = 1,

    /// <summary>El Coordinador desactivó al miembro del comité (HU-14 FA-3).</summary>
    MiembroDesactivado = 2
}
