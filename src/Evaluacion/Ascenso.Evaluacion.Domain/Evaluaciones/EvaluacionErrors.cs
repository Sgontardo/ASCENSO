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

    /// <summary>
    /// CA-17.1 y RD-63: el expediente y la rúbrica se muestran, y la evaluación se guarda o se envía, solo después de
    /// declarar sin conflicto.
    /// </summary>
    public static readonly Error DeclaracionPendiente = new(
        "Evaluacion.DeclaracionPendiente",
        "Debe declarar si tiene conflicto de interés con el postulante antes de ver el expediente.");

    // ── HU-18: borrador y envío ──

    public const string CodigoNotasIncompletas = "Evaluacion.NotasIncompletas";
    public const string CodigoPuntuacionFueraDeRango = "Evaluacion.PuntuacionFueraDeRango";
    public const string CodigoCriterioDesconocido = "Evaluacion.CriterioDesconocido";

    /// <summary>CA-18.5, FA-5: una evaluación Enviada no se modifica ni se vuelve a enviar.</summary>
    public static readonly Error YaEnviada = new(
        "Evaluacion.YaEnviada",
        "La evaluación ya fue enviada y no se puede modificar.");

    /// <summary>RD-63: el mismo código que <see cref="DeclaracionPendiente"/>, con un mensaje para guardar o enviar.</summary>
    public static readonly Error DeclaracionPendienteParaEvaluar = new(
        DeclaracionPendiente.Codigo,
        "Debe declarar si tiene conflicto de interés con el postulante antes de evaluar la postulación.");

    /// <summary>HU-18 FA-4: el mismo código que <see cref="RevisionCerrada"/>, con el mensaje de la HU-18.</summary>
    public static readonly Error RevisionCerradaParaEvaluar = new(
        RevisionCerrada.Codigo,
        "La revisión del ciclo terminó: ya no se puede guardar ni enviar la evaluación.");

    /// <summary>HU-18 FA-2: señala los criterios sin puntuación o sin comentario.</summary>
    public static Error NotasIncompletas(IEnumerable<string> criterios) => new(
        CodigoNotasIncompletas,
        $"Debe puntuar y comentar todos los criterios antes de enviar. Criterios incompletos: {string.Join(", ", criterios)}.");

    /// <summary>HU-18 FA-3, CA-18.3: indica el rango permitido del criterio.</summary>
    public static Error PuntuacionFueraDeRango(string criterio, decimal minimo, decimal maximo) => new(
        CodigoPuntuacionFueraDeRango,
        $"La puntuación de «{criterio}» debe estar entre {Numero(minimo)} y {Numero(maximo)}.");

    /// <summary>RD-64: la nota es de un criterio que no pertenece a la rúbrica del ciclo.</summary>
    public static Error CriterioDesconocido(CriterioId criterioId) => new(
        CodigoCriterioDesconocido,
        $"El criterio {criterioId} no pertenece a la rúbrica del ciclo.");

    // ── HU-19: visibilidad cruzada ──

    /// <summary>RN-08, HU-19: con el periodo abierto no se muestran puntuaciones de otros evaluadores.</summary>
    public static readonly Error RevisionAbierta = new(
        "Evaluacion.RevisionAbierta",
        "Las puntuaciones de los demás evaluadores se muestran al cerrar la revisión.");

    /// <summary>
    /// RN-02, RN-08, HU-19 CA-19.4, RD-75: solo evaluadores con evaluación Enviada pueden ver las puntuaciones
    /// del comité. El código termina en "AccesoDenegado" para que la API responda 403.
    /// </summary>
    public static readonly Error PuntuacionesAccesoDenegado = new(
        "Evaluacion.PuntuacionesAccesoDenegado",
        "Solo los evaluadores con evaluación enviada en esta postulación pueden ver las puntuaciones del comité.");

    // ── HU-22: evaluación adicional ──

    /// <summary>
    /// RD-91, RD-94: una evaluación adicional vencida no admite declaración, borrador ni envío; su estado, sus
    /// notas y su puntaje se conservan y la discrepancia sigue pendiente.
    /// </summary>
    public static readonly Error AdicionalVencida = new(
        "Evaluacion.AdicionalVencida",
        "La fecha límite de la evaluación adicional venció: ya no se puede declarar, guardar ni enviar.");


    private static string Numero(decimal valor) =>
        valor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
