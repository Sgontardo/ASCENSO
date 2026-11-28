using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Enum que identifica el tipo de cobertura para EF Core discriminador.
/// </summary>
public enum TipoCobertura
{
    Total = 1,
    Parcial = 2,
    MontoFijo = 3
}

/// <summary>
/// Value Object abstracto que representa la estrategia de cobertura de una beca (Strategy).
/// Cada variante encapsula su propia validación y cálculo de monto.
/// </summary>
public abstract record Cobertura
{
    public abstract TipoCobertura Tipo { get; }

    /// <summary>Valida que los parámetros internos sean coherentes.</summary>
    public abstract Result Validar();

    /// <summary>Calcula el monto cubierto dado el costo de matrícula de referencia.</summary>
    public abstract Dinero CalcularMonto(Dinero costoMatricula);

    // ── Fábricas estáticas ────────────────────────────────────────────────────

    /// <summary>Cobertura total: cubre el 100% del costo.</summary>
    public static Cobertura Total() => new CoberturaTotal();

    /// <summary>
    /// Cobertura parcial: cubre un porcentaje entero entre 1 y 99 (FA-4).
    /// </summary>
    public static Result<Cobertura> Parcial(int porcentaje)
    {
        var instancia = new CoberturaParcial(porcentaje);
        var validacion = instancia.Validar();
        return validacion.EsExito
            ? Result.Success<Cobertura>(instancia)
            : Result.Failure<Cobertura>(validacion.Error);
    }

    /// <summary>
    /// Cobertura de monto fijo por periodo: el monto debe ser > 0 (FA-4).
    /// </summary>
    public static Result<Cobertura> MontoFijo(Dinero monto)
    {
        var instancia = new CoberturaMontoFijo(monto);
        var validacion = instancia.Validar();
        return validacion.EsExito
            ? Result.Success<Cobertura>(instancia)
            : Result.Failure<Cobertura>(validacion.Error);
    }
}

// ── Variantes concretas ───────────────────────────────────────────────────────

/// <summary>Cobertura total: el monto cubierto es igual al costo de referencia.</summary>
public sealed record CoberturaTotal : Cobertura
{
    public override TipoCobertura Tipo => TipoCobertura.Total;

    public override Result Validar() => Result.Success();

    public override Dinero CalcularMonto(Dinero costoMatricula) => costoMatricula;
}

/// <summary>
/// Cobertura parcial: porcentaje entero entre 1 y 99 inclusive (FA-4).
/// 0 y 100 son inválidos (0 = sin cobertura, 100 = debería usar CoberturaTotal).
/// </summary>
public sealed record CoberturaParcial(int Porcentaje) : Cobertura
{
    public override TipoCobertura Tipo => TipoCobertura.Parcial;

    public override Result Validar() =>
        Porcentaje is >= 1 and <= 99
            ? Result.Success()
            : Result.Failure(ProgramaErrors.PorcentajeInvalido);

    public override Dinero CalcularMonto(Dinero costoMatricula) =>
        costoMatricula.Multiplicar(Porcentaje / 100m);
}

/// <summary>
/// Cobertura de monto fijo por periodo: el monto debe ser mayor que cero (FA-4).
/// </summary>
public sealed record CoberturaMontoFijo(Dinero Monto) : Cobertura
{
    public override TipoCobertura Tipo => TipoCobertura.MontoFijo;

    public override Result Validar() =>
        Monto.Valor > 0
            ? Result.Success()
            : Result.Failure(ProgramaErrors.MontoFijoInvalido);

    public override Dinero CalcularMonto(Dinero _) => Monto;
}
