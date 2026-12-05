using System.Text.RegularExpressions;

namespace Ascenso.Desembolsos.Domain.Comun;

public static class PeriodoErrors
{
    public static readonly Error CodigoInvalido =
        new("Periodo.CodigoInvalido", "El código del periodo debe tener el formato 2026-1 o 2026-I.");

    public static readonly Error FechasInvalidas =
        new("Periodo.FechasInvalidas", "La fecha de fin del periodo no puede ser anterior a la de inicio.");
}

/// <summary>
/// Código de periodo académico. Acepta "2026-1" (Área 7) y "2026-I" (Área 1) sin normalizar el texto;
/// el orden y la igualdad usan (año, número), así que ambos formatos del mismo periodo son equivalentes.
/// </summary>
public sealed partial class PeriodoAcademico
    : IComparable<PeriodoAcademico>, IEquatable<PeriodoAcademico>
{
    [GeneratedRegex(@"^(\d{4})-([1-9]|IV|I{1,3})$")]
    private static partial Regex Formato();

    public string Codigo { get; }
    public int Anio { get; }
    public int Numero { get; }

    private PeriodoAcademico(string codigo, int anio, int numero)
    {
        Codigo = codigo;
        Anio = anio;
        Numero = numero;
    }

    public static Result<PeriodoAcademico> Crear(string? codigo)
    {
        var limpio = codigo?.Trim();
        if (string.IsNullOrEmpty(limpio))
            return PeriodoErrors.CodigoInvalido;

        var m = Formato().Match(limpio);
        if (!m.Success)
            return PeriodoErrors.CodigoInvalido;

        var numero = m.Groups[2].Value switch
        {
            "I" => 1,
            "II" => 2,
            "III" => 3,
            "IV" => 4,
            var n => int.Parse(n)
        };

        return new PeriodoAcademico(limpio, int.Parse(m.Groups[1].Value), numero);
    }

    public int CompareTo(PeriodoAcademico? otro)
    {
        if (otro is null) return 1;
        var porAnio = Anio.CompareTo(otro.Anio);
        return porAnio != 0 ? porAnio : Numero.CompareTo(otro.Numero);
    }

    public bool Equals(PeriodoAcademico? otro) => otro is not null && Anio == otro.Anio && Numero == otro.Numero;
    public override bool Equals(object? obj) => Equals(obj as PeriodoAcademico);
    public override int GetHashCode() => HashCode.Combine(Anio, Numero);
    public override string ToString() => Codigo;

    public static bool operator ==(PeriodoAcademico? a, PeriodoAcademico? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(PeriodoAcademico? a, PeriodoAcademico? b) => !(a == b);
    public static bool operator <(PeriodoAcademico a, PeriodoAcademico b) => a.CompareTo(b) < 0;
    public static bool operator >(PeriodoAcademico a, PeriodoAcademico b) => a.CompareTo(b) > 0;
    public static bool operator <=(PeriodoAcademico a, PeriodoAcademico b) => a.CompareTo(b) <= 0;
    public static bool operator >=(PeriodoAcademico a, PeriodoAcademico b) => a.CompareTo(b) >= 0;
}
