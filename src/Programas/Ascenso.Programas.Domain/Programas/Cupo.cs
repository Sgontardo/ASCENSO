using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Value Object que representa el cupo de un programa (número entero > 0).
/// </summary>
public sealed record Cupo
{
    public int Valor { get; }

    private Cupo(int valor) => Valor = valor;

    public static Result<Cupo> Crear(int valor)
    {
        if (valor <= 0)
            return Result.Failure<Cupo>(CupoErrors.DebeSerPositivo);

        return Result.Success(new Cupo(valor));
    }

    public override string ToString() => Valor.ToString();

    private static class CupoErrors
    {
        public static readonly Error DebeSerPositivo = new("Cupo.DebeSerPositivo",
            "El cupo debe ser mayor que cero.");
    }
}
