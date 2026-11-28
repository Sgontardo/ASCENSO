using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Value Object que representa la duración de un programa en periodos académicos (entero > 0).
/// </summary>
public sealed record DuracionEnPeriodos
{
    public int Valor { get; }

    private DuracionEnPeriodos(int valor) => Valor = valor;

    public static Result<DuracionEnPeriodos> Crear(int valor)
    {
        if (valor <= 0)
            return Result.Failure<DuracionEnPeriodos>(DuracionErrors.DebeSerPositivo);

        return Result.Success(new DuracionEnPeriodos(valor));
    }

    public override string ToString() => Valor.ToString();

    private static class DuracionErrors
    {
        public static readonly Error DebeSerPositivo = new("DuracionEnPeriodos.DebeSerPositivo",
            "La duración del programa debe ser mayor que cero periodos.");
    }
}
