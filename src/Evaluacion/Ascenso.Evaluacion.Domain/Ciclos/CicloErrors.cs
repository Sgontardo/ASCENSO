using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>Errores esperados del negocio del ciclo de evaluación (D-A2-02).</summary>
public static class CicloErrors
{
    /// <summary>
    /// El ciclo de postulación no existe o no es del programa indicado (HU-15 precondiciones, RD-46).
    /// No distingue los dos casos para no revelar ciclos de otros programas.
    /// </summary>
    public static readonly Error NoEncontrado = new(
        "Ciclo.NoEncontrado",
        "No se encontró el ciclo de postulación en este programa.");

    /// <summary>RD-41: no se inicia la evaluación sin una rúbrica Vigente.</summary>
    public static readonly Error RubricaNoVigente = new(
        "Ciclo.RubricaNoVigente",
        "El ciclo necesita una rúbrica Vigente para asignar evaluadores.");

    /// <summary>RD-47: la primera asignación del ciclo fija la fecha límite de revisión.</summary>
    public static readonly Error FechaLimiteRequerida = new(
        "Ciclo.FechaLimiteRequerida",
        "Debe indicar la fecha límite de revisión en la primera asignación del ciclo.");

    /// <summary>RD-47: la fecha límite de revisión debe ser futura.</summary>
    public static readonly Error FechaLimiteNoFutura = new(
        "Ciclo.FechaLimiteNoFutura",
        "La fecha límite de revisión debe ser posterior al momento actual.");

    /// <summary>RD-55 y RD-74: con la revisión cerrada no se asignan evaluadores ni se vuelve a cerrar.</summary>
    public static readonly Error PeriodoDeRevisionCerrado = new(
        "Ciclo.PeriodoDeRevisionCerrado",
        "La revisión del ciclo está cerrada: no se pueden asignar evaluadores ni volver a cerrarla.");

    // ── HU-19: cierre del periodo de revisión ──

    public const string CodigoEvaluacionesPendientes = "Ciclo.EvaluacionesPendientes";
    public const string CodigoPostulacionesBajoMinimo = "Ciclo.PostulacionesBajoMinimo";

    /// <summary>RD-74: no se puede cerrar un periodo de revisión que aún no inició.</summary>
    public static readonly Error RevisionNoIniciada = new(
        "Ciclo.RevisionNoIniciada",
        "La revisión del ciclo aún no ha comenzado.");

    /// <summary>HU-19 FA-1, CA-19.2, RD-72: evaluaciones Asignadas o En borrador impiden el cierre.</summary>
    public static Error EvaluacionesPendientes(int cantidad, IEnumerable<string> detalle) => new(
        CodigoEvaluacionesPendientes,
        $"Existen {cantidad} evaluaciones pendientes de envío: {string.Join("; ", detalle)}.");

    /// <summary>HU-19 FA-2, RD-73: postulaciones sin el mínimo de evaluaciones Enviadas impiden el cierre.</summary>
    public static Error PostulacionesBajoMinimo(IEnumerable<string> detalle) => new(
        CodigoPostulacionesBajoMinimo,
        $"No todas las postulaciones tienen el mínimo de evaluaciones enviadas: {string.Join("; ", detalle)}.");
}
