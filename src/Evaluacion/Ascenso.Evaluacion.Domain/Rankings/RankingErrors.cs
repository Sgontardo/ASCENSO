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
}
