using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Value Object que representa el nombre de un programa de becas.
/// Reglas: 3–120 caracteres, recortado de espacios al inicio/fin, comparación normalizada (sin mayúsculas).
/// </summary>
public sealed record NombrePrograma
{
    public string Valor { get; }

    /// <summary>Versión normalizada para comparación e índice único (minúsculas, sin espacios sobrantes).</summary>
    public string Normalizado { get; }

    private NombrePrograma(string valor)
    {
        Valor = valor;
        Normalizado = valor.Trim().ToLowerInvariant();
    }

    public static Result<NombrePrograma> Crear(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            return Result.Failure<NombrePrograma>(NombreProgramaErrors.Vacio);

        var recortado = nombre.Trim();

        if (recortado.Length < 3)
            return Result.Failure<NombrePrograma>(NombreProgramaErrors.DemasiadoCorto);

        if (recortado.Length > 120)
            return Result.Failure<NombrePrograma>(NombreProgramaErrors.DemasiadoLargo);

        return Result.Success(new NombrePrograma(recortado));
    }

    public override string ToString() => Valor;

    private static class NombreProgramaErrors
    {
        public static readonly Error Vacio = new("NombrePrograma.Vacio",
            "El nombre del programa no puede estar vacío.");
        public static readonly Error DemasiadoCorto = new("NombrePrograma.DemasiadoCorto",
            "El nombre del programa debe tener al menos 3 caracteres.");
        public static readonly Error DemasiadoLargo = new("NombrePrograma.DemasiadoLargo",
            "El nombre del programa no puede exceder los 120 caracteres.");
    }
}
