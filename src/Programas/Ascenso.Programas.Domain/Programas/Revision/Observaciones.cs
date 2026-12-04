using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Value Object: texto con el que la Dirección devuelve un programa al Coordinador (HU-28 FA-1, CA-28.3).
/// Se recorta; no puede quedar vacío; máximo 2.000 caracteres.
/// </summary>
public sealed record Observaciones
{
    public const int LargoMaximo = 2_000;

    public string Valor { get; }

    private Observaciones(string valor) => Valor = valor;

    public static Result<Observaciones> Crear(string? texto)
    {
        var limpio = texto?.Trim() ?? string.Empty;

        if (limpio.Length == 0)
            return Result.Failure<Observaciones>(RevisionErrors.ObservacionesRequeridas);

        if (limpio.Length > LargoMaximo)
            return Result.Failure<Observaciones>(RevisionErrors.ObservacionesDemasiadoLargas);

        return Result.Success(new Observaciones(limpio));
    }

    public override string ToString() => Valor;
}

/// <summary>Tipo de decisión de la Dirección sobre un programa Pendiente de aprobación.</summary>
public enum TipoDeDecision
{
    Aprobado = 1,
    Devuelto = 2
}

/// <summary>
/// Value Object: una decisión del historial de revisiones del programa (HU-28, spec §7).
/// <paramref name="Texto"/> son las observaciones (devolución) o el comentario opcional (aprobación).
/// </summary>
public sealed record DecisionDeRevision(
    TipoDeDecision Tipo,
    Guid DecisorId,
    DateTimeOffset Fecha,
    int VersionRevisada,
    string? Texto);
