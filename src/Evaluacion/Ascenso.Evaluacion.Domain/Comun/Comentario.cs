namespace Ascenso.Evaluacion.Domain.Comun;

/// <summary>
/// Fundamento escrito de la puntuación de un criterio (HU-18). No puede ser vacío ni solo espacios; se guarda sin
/// los espacios de los extremos. El largo máximo (2000, RD-67) lo controla el validador del caso de uso.
/// </summary>
public sealed record Comentario
{
    public const int LargoMaximo = 2000;

    public static readonly Error Requerido = new("Comentario.Requerido", "Debe escribir un comentario.");

    private Comentario(string texto) => Texto = texto;

    public string Texto { get; }

    public static Result<Comentario> Crear(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? Requerido : new Comentario(texto.Trim());

    public override string ToString() => Texto;
}
