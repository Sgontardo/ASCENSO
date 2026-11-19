namespace Becas.Domain.Shared;

/// <summary>Representa un error de dominio con código estable y descripción legible.</summary>
public sealed record Error(string Codigo, string Descripcion)
{
    public static readonly Error Ninguno = new(string.Empty, string.Empty);

    public override string ToString() => $"{Codigo}: {Descripcion}";
}
