using System.Globalization;

namespace Ascenso.GestionDeBecas.Domain.Comun;

public static class DineroErrors
{
    public static readonly Error MontoNegativo =
        new("Dinero.MontoNegativo", "El monto no puede ser negativo.");

    public static readonly Error DemasiadosDecimales =
        new("Dinero.DemasiadosDecimales", "El monto admite como máximo dos decimales.");

    public static readonly Error MonedaInvalida =
        new("Dinero.MonedaInvalida", "La moneda debe ser un código de tres letras (por ejemplo, USD).");

    public static readonly Error MonedaDistinta =
        new("Dinero.MonedaDistinta", "No se pueden operar montos de monedas distintas.");

    public static readonly Error ResultadoNegativo =
        new("Dinero.ResultadoNegativo", "La resta daría un monto negativo.");

    public static readonly Error PartesInvalidas =
        new("Dinero.PartesInvalidas", "El monto debe repartirse en al menos una parte.");

    public static readonly Error MontoInsuficienteParaRepartir =
        new("Dinero.MontoInsuficienteParaRepartir", "El monto es demasiado pequeño para repartirlo en esa cantidad de cuotas.");
}

/// <summary>
/// Monto no negativo con dos decimales como máximo y su moneda. Nunca double/float.
/// Shared Kernel: misma definición que <c>Ascenso.Desembolsos.Domain.Comun.Dinero</c> (decisión 10).
/// Sumar y comparar entre monedas distintas es un error de programación (lanza); restar devuelve Result.
/// </summary>
public readonly record struct Dinero : IComparable<Dinero>
{
    public decimal Monto { get; }
    public string Moneda { get; }

    private Dinero(decimal monto, string moneda)
    {
        Monto = monto;
        Moneda = moneda;
    }

    public bool EsPositivo => Monto > 0m;

    public static Result<Dinero> Crear(decimal monto, string? moneda)
    {
        var codigo = moneda?.Trim().ToUpperInvariant();
        if (codigo is not { Length: 3 } || !codigo.All(char.IsAsciiLetterUpper))
            return DineroErrors.MonedaInvalida;
        if (monto < 0m)
            return DineroErrors.MontoNegativo;
        if (decimal.Round(monto, 2) != monto)
            return DineroErrors.DemasiadosDecimales;

        return new Dinero(monto, codigo);
    }

    public static Dinero Cero(string moneda) => Crear(0m, moneda).Valor;

    public Result<Dinero> Restar(Dinero otro)
    {
        if (Moneda != otro.Moneda)
            return DineroErrors.MonedaDistinta;
        if (otro.Monto > Monto)
            return DineroErrors.ResultadoNegativo;

        return new Dinero(Monto - otro.Monto, Moneda);
    }

    /// <summary>
    /// Reparte el monto en cuotas con dos decimales: todas iguales (truncadas) y la última absorbe el resto,
    /// de modo que la suma es exactamente el monto. Falla si alguna cuota quedaría en cero.
    /// </summary>
    public Result<IReadOnlyList<Dinero>> Repartir(int partes)
    {
        if (partes <= 0)
            return DineroErrors.PartesInvalidas;

        var cuotaBase = decimal.Round(Monto / partes, 2, MidpointRounding.ToZero);
        if (cuotaBase <= 0m)
            return DineroErrors.MontoInsuficienteParaRepartir;

        var cuotas = new List<Dinero>(partes);
        for (var i = 0; i < partes - 1; i++)
            cuotas.Add(new Dinero(cuotaBase, Moneda));
        cuotas.Add(new Dinero(Monto - cuotaBase * (partes - 1), Moneda));

        return Result.Exito<IReadOnlyList<Dinero>>(cuotas);
    }

    public static Dinero operator +(Dinero a, Dinero b)
    {
        MismaMoneda(a, b);
        return new Dinero(a.Monto + b.Monto, a.Moneda);
    }

    public int CompareTo(Dinero otro)
    {
        MismaMoneda(this, otro);
        return Monto.CompareTo(otro.Monto);
    }

    public static bool operator <(Dinero a, Dinero b) => a.CompareTo(b) < 0;
    public static bool operator >(Dinero a, Dinero b) => a.CompareTo(b) > 0;
    public static bool operator <=(Dinero a, Dinero b) => a.CompareTo(b) <= 0;
    public static bool operator >=(Dinero a, Dinero b) => a.CompareTo(b) >= 0;

    public override string ToString() => $"{Monto.ToString("0.00", CultureInfo.InvariantCulture)} {Moneda}";

    private static void MismaMoneda(Dinero a, Dinero b)
    {
        if (a.Moneda != b.Moneda)
            throw new InvalidOperationException(
                $"No se pueden operar monedas distintas ({a.Moneda} y {b.Moneda}).");
    }
}
