using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Recordatorios;

public enum TipoDePlazo
{
    CierreDeCiclo,
    Subsanacion,
    RespuestaAOferta,
    Compromiso,
    ReporteAcademico,
    VentanaDeRenovacion,
    RevisionDelComite
}

public enum EstadoDePlazo
{
    Pendiente,
    Cumplido,
    Anulado
}

/// <summary>
/// Días de antelación de los recordatorios de un programa: entre 1 y 5 valores positivos (hasta 90 días), sin
/// repetidos, guardados de mayor a menor. Por defecto 7 y 2.
/// </summary>
public sealed record Antelaciones
{
    public const int Maximo = 5;
    public const int DiasMaximos = 90;
    public static readonly Antelaciones PorDefecto = new(new[] { 7, 2 });

    public IReadOnlyList<int> Dias { get; }

    private Antelaciones(IReadOnlyList<int> dias) => Dias = dias;

    public static Result<Antelaciones> Crear(IEnumerable<int>? dias)
    {
        var lista = dias?.ToList() ?? new List<int>();
        if (lista.Count is 0 or > Maximo)
            return RecordatoriosErrors.CantidadDeAntelacionesInvalida;
        if (lista.Any(d => d is <= 0 or > DiasMaximos))
            return RecordatoriosErrors.AntelacionFueraDeRango;
        if (lista.Distinct().Count() != lista.Count)
            return RecordatoriosErrors.AntelacionRepetida;
        return new Antelaciones(lista.OrderByDescending(d => d).ToList());
    }

    public static Antelaciones Desde(IEnumerable<int> dias) => Crear(dias).Valor;

    public bool Equals(Antelaciones? otra) => otra is not null && Dias.SequenceEqual(otra.Dias);

    public override int GetHashCode() => Dias.Aggregate(17, (h, d) => h * 31 + d);
}

/// <summary>
/// Horas de antelación de los recordatorios al comité (HU-64): entre 1 y 5 valores de 1 a 720 horas, sin repetidos,
/// de mayor a menor. Por defecto 72 y 24; la última es la de urgencia (CA-64.4).
/// </summary>
public sealed record AntelacionesDelComite
{
    public const int HorasMaximas = 720;
    public static readonly AntelacionesDelComite PorDefecto = new(new[] { 72, 24 });

    public IReadOnlyList<int> Horas { get; }

    private AntelacionesDelComite(IReadOnlyList<int> horas) => Horas = horas;

    public int DeUrgencia => Horas[^1];

    public static Result<AntelacionesDelComite> Crear(IEnumerable<int>? horas)
    {
        var lista = horas?.ToList() ?? new List<int>();
        if (lista.Count is 0 or > Antelaciones.Maximo)
            return RecordatoriosErrors.CantidadDeHorasInvalida;
        if (lista.Any(h => h is <= 0 or > HorasMaximas))
            return RecordatoriosErrors.HorasFueraDeRango;
        if (lista.Distinct().Count() != lista.Count)
            return RecordatoriosErrors.AntelacionRepetida;
        return new AntelacionesDelComite(lista.OrderByDescending(h => h).ToList());
    }

    public static AntelacionesDelComite Desde(IEnumerable<int> horas) => Crear(horas).Valor;

    public bool Equals(AntelacionesDelComite? otra) => otra is not null && Horas.SequenceEqual(otra.Horas);

    public override int GetHashCode() => Horas.Aggregate(17, (h, d) => h * 31 + d);
}

/// <summary>Lo que toca recordar al comité ahora: la antelación en horas y si es la de urgencia.</summary>
public sealed record RecordatorioDelComite(int Horas, bool Urgente, int Pendientes);

/// <summary>Asignaciones de un evaluador pendientes de aviso, agrupadas por el lote que las originó (HU-64 CA-64.1).</summary>
public sealed record LoteDeAvisoPendiente(Guid? LoteId, List<Guid> Evaluaciones, DateTimeOffset UltimaAsignacionEn);

/// <summary>Aviso listo para un lote cerrado: su lote (o null si es el respaldo por ventana) y cuántas asignaciones agrupa.</summary>
public sealed record AvisoDeLoteListo(Guid? LoteId, int Cantidad);
