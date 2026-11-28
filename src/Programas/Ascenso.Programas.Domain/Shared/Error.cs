namespace Ascenso.Programas.Domain.Shared;

/// <summary>Representa un error de dominio con código estable y descripción legible.</summary>
/// <param name="Detalles">Opcional: elementos señalados por el error (p. ej. los faltantes de completitud, HU-27).</param>
public sealed record Error(string Codigo, string Descripcion, IReadOnlyList<DetalleDeError>? Detalles = null)
{
    public static readonly Error Ninguno = new(string.Empty, string.Empty);

    public override string ToString() => $"{Codigo}: {Descripcion}";
}

/// <summary>Elemento concreto que señala un error: código estable y elemento (campo, universidad, condición…).</summary>
public sealed record DetalleDeError(string Codigo, string Elemento);
