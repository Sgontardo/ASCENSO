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
