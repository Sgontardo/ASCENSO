using System.Globalization;

namespace Ascenso.Evaluacion.Domain.Comun;

/// <summary>
/// Monto monetario no negativo con máximo 2 decimales, en la moneda única de la Fundación
/// (alineado con D-A3-11 del Área 3, RD-80).
/// </summary>
public sealed record Dinero
{
    public static readonly Error Negativo = new("Dinero.Negativo", "El monto no puede ser negativo.");
    public static readonly Error DecimalesExcesivos = new("Dinero.DecimalesExcesivos", "El monto no puede tener más de dos decimales.");
    public static readonly Dinero Cero = new(0m);

    private Dinero(decimal valor) => Valor = valor;

    public decimal Valor { get; }

    public static Result<Dinero> Crear(decimal valor)
    {
        if (valor < 0m)
            return Negativo;

        var redondeado = decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
        if (valor != redondeado)
            return DecimalesExcesivos;

        return new Dinero(redondeado);
    }

    public Dinero Sumar(Dinero otro) => new(decimal.Round(Valor + otro.Valor, 2, MidpointRounding.AwayFromZero));

    public Result<Dinero> Restar(Dinero otro) =>
        otro.Valor > Valor ? Negativo : new Dinero(decimal.Round(Valor - otro.Valor, 2, MidpointRounding.AwayFromZero));

    public bool CabeEn(Dinero presupuesto) => Valor <= presupuesto.Valor;

    public static Dinero Sumar(IEnumerable<Dinero> montos) =>
        new(decimal.Round(montos.Sum(m => m.Valor), 2, MidpointRounding.AwayFromZero));

    public override string ToString() => Valor.ToString("0.00", CultureInfo.InvariantCulture);
}
