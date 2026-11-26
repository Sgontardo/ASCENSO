using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

public enum EstadoRanking
{
    Preliminar = 1,
    Emitido = 2
}

public enum UbicacionRespectoDelCorte
{
    DentroDelCorte = 1,
    ListaDeEspera = 2,
    BajoPuntajeMinimo = 3
}

public enum TipoDeCasoLimite
{
    Empate = 1,
    PresupuestoInsuficiente = 2
}

/// <summary>Marca de discrepancia en una posición del ranking (HU-20 paso 3, HU-21, HU-22).</summary>
public sealed record Discrepancia
{
    /// <summary>Forma de resolución que conserva la marca al recalcular (HU-21 FA-3, RD-87).</summary>
    public const string FormaDecisionJustificada = "DecisionJustificada";

    private Discrepancia() { } // EF Core

    public Discrepancia(decimal diferencia, bool resuelta = false, string? formaDeResolucion = null, string? justificacion = null)
    {
        Diferencia = decimal.Round(diferencia, 2, MidpointRounding.AwayFromZero);
        Resuelta = resuelta;
        FormaDeResolucion = formaDeResolucion;
        Justificacion = justificacion;
    }

    public decimal Diferencia { get; private set; }
    public bool Resuelta { get; private set; }
    public string? FormaDeResolucion { get; private set; }
    public string? Justificacion { get; private set; }

    /// <summary>Resuelta por decisión justificada del Coordinador: es la única forma que se conserva sin reevaluar (RD-87).</summary>
    public bool EsDecisionJustificada =>
        Resuelta && string.Equals(FormaDeResolucion, FormaDecisionJustificada, StringComparison.Ordinal);

    /// <summary>Diferencia máx − mín entre puntajes Enviados; null si solo hay una evaluación (HU-21 FA-2).</summary>
    public static decimal? Entre(IReadOnlyCollection<Puntaje> puntajes)
    {
        if (puntajes.Count < 2)
            return null;

        var max = puntajes.Max(p => p.Valor);
        var min = puntajes.Min(p => p.Valor);
        return decimal.Round(max - min, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>Snapshot del cupo del ciclo y presupuesto disponible consultados al Área 3 al consolidar.</summary>
public sealed record CondicionesDeOtorgamiento
{
    private CondicionesDeOtorgamiento() { } // EF Core

    public CondicionesDeOtorgamiento(int cupoDelCiclo, Dinero presupuestoDisponible)
    {
        if (cupoDelCiclo < 0)
            throw new ArgumentOutOfRangeException(nameof(cupoDelCiclo), "El cupo del ciclo no puede ser negativo.");

        CupoDelCiclo = cupoDelCiclo;
        PresupuestoDisponible = presupuestoDisponible;
    }

    public int CupoDelCiclo { get; private set; }
    public Dinero PresupuestoDisponible { get; private set; } = Dinero.Cero;
}

/// <summary>Ubicación de la línea de corte (0 = nadie seleccionado) y recursos acumulados dentro del corte.</summary>
public sealed record LineaDeCorte
{
    private LineaDeCorte() { } // EF Core

    public LineaDeCorte(int ultimaPosicionDentro, int cupoUsado, Dinero presupuestoUsado)
    {
        UltimaPosicionDentro = ultimaPosicionDentro;
        CupoUsado = cupoUsado;
        PresupuestoUsado = presupuestoUsado;
    }

    public int UltimaPosicionDentro { get; private set; }
    public int CupoUsado { get; private set; }
    public Dinero PresupuestoUsado { get; private set; } = Dinero.Cero;

    public static LineaDeCorte SinSeleccionados() => new(0, 0, Dinero.Cero);
}

/// <summary>Fecha límite de vigencia de la lista de espera fijada al emitir el ranking (HU-20 paso 8, RD-85).</summary>
public sealed record VigenciaDeListaDeEspera
{
    private VigenciaDeListaDeEspera() { } // EF Core

    private VigenciaDeListaDeEspera(DateOnly hasta) => Hasta = hasta;

    public DateOnly Hasta { get; private set; }

    public static Result<VigenciaDeListaDeEspera> Crear(DateOnly hasta, DateOnly hoy) =>
        hasta > hoy ? new VigenciaDeListaDeEspera(hasta) : RankingErrors.VigenciaNoFutura;
}

/// <summary>Entrada de una postulación En evaluación para el servicio de consolidación (solo puntajes Enviados).</summary>
public sealed record PostulacionAConsolidar(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    string NombreDelPostulante,
    DateTimeOffset RecibidaEn,
    Dinero MontoEstimado,
    IReadOnlyList<Puntaje> PuntajesEnviados);

/// <summary>Salida del servicio de consolidación por postulación, ya ordenada para la política de línea de corte.</summary>
public sealed record ResultadoDeConsolidacion(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    string NombreDelPostulante,
    DateTimeOffset RecibidaEn,
    Puntaje PuntajeConsolidado,
    Dinero MontoEstimado,
    Discrepancia? Discrepancia,
    IReadOnlyList<decimal> PuntajesOriginales);
