using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

/// <summary>Errores esperados del negocio del agregado Ranking (HU-20, D-A2-02).</summary>
public static class RankingErrors
{
    public const string CodigoDiscrepanciasPendientes = "Ranking.DiscrepanciasPendientes";
    public const string CodigoEmpatesEnLineaDeCorte = "Ranking.EmpatesEnLineaDeCorte";
    public const string CodigoCondicionesNoDisponibles = "Ranking.CondicionesNoDisponibles";

    public static readonly Error NoEncontrado = new(
        "Ranking.NoEncontrado",
        "No existe un ranking consolidado para este ciclo.");

    /// <summary>HU-20 FA-1: no se consolida mientras la revisión del ciclo siga abierta.</summary>
    public static readonly Error RevisionNoCerrada = new(
        "Ranking.RevisionNoCerrada",
        "Primero debe cerrarse el periodo de revisión del ciclo (HU-19) antes de consolidar.");

    /// <summary>HU-20 CA-20.7: un ranking Emitido es definitivo e inmutable.</summary>
    public static readonly Error YaEmitido = new(
        "Ranking.YaEmitido",
        "El ranking ya fue emitido y no puede recalcularse ni emitirse nuevamente.");

    /// <summary>RD-85: la fecha de vigencia de la lista de espera debe ser posterior a hoy.</summary>
    public static readonly Error VigenciaNoFutura = new(
        "Ranking.VigenciaNoFutura",
        "La fecha de vigencia de la lista de espera debe ser posterior a la fecha actual.");

    /// <summary>RD-81: no se puede consolidar una postulación sin evaluaciones Enviadas.</summary>
    public static Error SinEvaluacionesEnviadas(string nombre) => new(
        "Ranking.SinEvaluacionesEnviadas",
        $"La postulación «{nombre}» no tiene evaluaciones enviadas para consolidar.");

    /// <summary>HU-20 CA-20.5, FA-2: discrepancias sin resolver bloquean la emisión.</summary>
    public static Error DiscrepanciasPendientes(IReadOnlyCollection<string> postulaciones) => new(
        CodigoDiscrepanciasPendientes,
        $"Hay {postulaciones.Count} postulación(es) en discrepancia sin resolver: {string.Join(", ", postulaciones)}.");

    /// <summary>HU-20 FA-3: empates en la línea de corte bloquean la emisión.</summary>
    public static Error EmpatesEnLineaDeCorte(IReadOnlyCollection<string> postulaciones) => new(
        CodigoEmpatesEnLineaDeCorte,
        $"Hay un empate en la línea de corte sin resolver entre: {string.Join(", ", postulaciones)}.");

    /// <summary>Falla del ACL ICondicionesDelPrograma (Área 3).</summary>
    public static Error CondicionesNoDisponibles(string detalle) => new(
        CodigoCondicionesNoDisponibles,
        $"No se pudieron obtener las condiciones de otorgamiento del programa: {detalle}");

    // ── HU-22: resolución de discrepancias ──

    /// <summary>HU-22 FA-1/CA-22.3: la decisión justificada exige un texto no vacío.</summary>
    public static readonly Error JustificacionDeDiscrepanciaRequerida = new(
        "Ranking.JustificacionDeDiscrepanciaRequerida",
        "Debe justificar la decisión sobre la discrepancia.");

    /// <summary>HU-22: la postulación no tiene una discrepancia pendiente que resolver.</summary>
    public static readonly Error SinDiscrepanciaPendiente = new(
        "Ranking.SinDiscrepanciaPendiente",
        "La postulación no tiene una discrepancia pendiente que resolver.");

    /// <summary>RD-93: mientras una adicional esté vigente no se acepta otra solicitud ni una decisión justificada.</summary>
    public static readonly Error EvaluacionAdicionalVigente = new(
        "Ranking.EvaluacionAdicionalVigente",
        "La postulación ya tiene una evaluación adicional vigente: espere su envío o su vencimiento.");

    /// <summary>La postulación no está En evaluación en el ciclo indicado.</summary>
    public static readonly Error PostulacionNoEncontrada = new(
        "Ranking.PostulacionNoEncontrada",
        "No se encontró la postulación En evaluación en este ciclo.");

    // ── HU-23: resolución de casos límite ──

    /// <summary>HU-23: el caso límite no existe en el ranking del ciclo.</summary>
    public static readonly Error CasoLimiteNoEncontrado = new(
        "Ranking.CasoLimiteNoEncontrado",
        "No se encontró el caso límite en el ranking de este ciclo.");

    /// <summary>HU-23: solo un caso límite pendiente puede resolverse.</summary>
    public static readonly Error CasoLimiteYaResuelto = new(
        "Ranking.CasoLimiteYaResuelto",
        "El caso límite ya fue resuelto.");

    /// <summary>HU-23 CA-23.3/FA-3: toda decisión final exige un texto no vacío.</summary>
    public static readonly Error JustificacionDeDecisionFinalRequerida = new(
        "Ranking.JustificacionDeDecisionFinalRequerida",
        "Es obligatorio justificar la decisión final");

    /// <summary>HU-23 CA-23.2/FA-2: en un empate se selecciona exactamente la cantidad de cupos en disputa.</summary>
    public static readonly Error CantidadDeSeleccionadasInvalida = new(
        "Ranking.CantidadDeSeleccionadasInvalida",
        "En un empate debe seleccionar exactamente la cantidad de cupos en disputa.");

    /// <summary>HU-23: la selección debe referirse a postulaciones del caso, sin repetirlas y con estado válido.</summary>
    public static readonly Error SeleccionDeCasoLimiteInvalida = new(
        "Ranking.SeleccionDeCasoLimiteInvalida",
        "Las postulaciones seleccionadas deben pertenecer al caso límite, no repetirse y estar en la lista de espera.");

    /// <summary>HU-23: el orden indicado para la lista de espera debe ser una permutación de las no seleccionadas.</summary>
    public static readonly Error OrdenDeListaDeEsperaInvalido = new(
        "Ranking.OrdenDeListaDeEsperaInvalido",
        "El orden indicado para la lista de espera no corresponde a las postulaciones no seleccionadas del empate.");

    /// <summary>HU-23: la selección no puede superar el cupo restante del ciclo.</summary>
    public static readonly Error CupoInsuficienteParaSeleccion = new(
        "Ranking.CupoInsuficienteParaSeleccion",
        "La selección supera el cupo restante del ciclo.");

    /// <summary>HU-23 FA-5: la selección excede el presupuesto restante, indicando el monto disponible.</summary>
    public static Error PresupuestoInsuficienteParaSeleccion(decimal disponible) => new(
        "Ranking.PresupuestoInsuficienteParaSeleccion",
        $"La selección excede el presupuesto restante disponible de {disponible.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}.");
}
