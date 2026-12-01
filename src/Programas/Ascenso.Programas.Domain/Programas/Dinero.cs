using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Value Object que representa un monto monetario con exactamente dos decimales.
/// Usa <see cref="decimal"/> (nunca float ni double) según las restricciones de la spec (proposal.md §4.2).
/// </summary>
public sealed record Dinero
{
    public decimal Valor { get; }

    private Dinero(decimal valor) => Valor = valor;

    /// <summary>Crea un <see cref="Dinero"/> validando que el valor no tenga más de 2 decimales.</summary>
    public static Result<Dinero> Crear(decimal valor)
    {
        if (TieneDecimalesExcesivos(valor))
            return Result.Failure<Dinero>(DineroErrors.DecimalesExcesivos);

        return Result.Success(new Dinero(valor));
    }

    /// <summary>
    /// Crea un <see cref="Dinero"/> no-negativo. Lanza si tiene decimales excesivos o es negativo.
    /// Para montos de aportes donde 0 no tiene sentido, usar <see cref="CrearPositivo"/>.
    /// </summary>
    public static Result<Dinero> CrearNoNegativo(decimal valor)
    {
        if (valor < 0)
            return Result.Failure<Dinero>(DineroErrors.Negativo);

        return Crear(valor);
    }

    /// <summary>Crea un <see cref="Dinero"/> estrictamente positivo (> 0).</summary>
    public static Result<Dinero> CrearPositivo(decimal valor)
    {
        if (valor <= 0)
            return Result.Failure<Dinero>(DineroErrors.DebeSerPositivo);

        return Crear(valor);
    }

    /// <summary>Suma dos <see cref="Dinero"/>. El resultado se trunca a 2 decimales.</summary>
    public static Dinero Sumar(IEnumerable<Dinero> montos)
    {
        var total = montos.Sum(d => d.Valor);
        return new Dinero(Math.Round(total, 2, MidpointRounding.AwayFromZero));
    }

    /// <summary>Multiplica el valor por un factor (p. ej. porcentaje / 100). Resultado a 2 decimales.</summary>
    public Dinero Multiplicar(decimal factor)
    {
        var resultado = Math.Round(Valor * factor, 2, MidpointRounding.AwayFromZero);
        return new Dinero(resultado);
    }

    private static bool TieneDecimalesExcesivos(decimal valor)
    {
        // Detectar si tiene más de 2 decimales: comparar con el valor redondeado
        var redondeado = Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        return valor != redondeado;
    }

    public override string ToString() => Valor.ToString("F2");

    private static class DineroErrors
    {
        public static readonly Error DecimalesExcesivos = new("Dinero.DecimalesExcesivos",
            "El monto no puede tener más de dos decimales.");
        public static readonly Error Negativo = new("Dinero.Negativo",
            "El monto no puede ser negativo.");
        public static readonly Error DebeSerPositivo = new("Dinero.DebeSerPositivo",
            "El monto debe ser mayor que cero.");
    }
}
