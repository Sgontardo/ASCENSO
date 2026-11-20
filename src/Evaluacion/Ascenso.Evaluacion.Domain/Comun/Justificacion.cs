namespace Ascenso.Evaluacion.Domain.Comun;

/// <summary>
/// Texto con el que se fundamenta una decisión excepcional (RN-03): la excepción de evaluador único (HU-16),
/// la decisión de una discrepancia (HU-22) o de un caso límite (HU-23). No puede ser vacío ni solo espacios;
/// se guarda sin los espacios de los extremos. Cada caso de uso traduce <see cref="Requerida"/> a su mensaje.
/// </summary>
public sealed record Justificacion
{
    public const string CodigoRequerida = "Justificacion.Requerida";

    public static readonly Error Requerida = new(CodigoRequerida, "Debe escribir una justificación.");

    private Justificacion(string texto) => Texto = texto;

    public string Texto { get; }

    public static Result<Justificacion> Crear(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? Requerida : new Justificacion(texto.Trim());

    public override string ToString() => Texto;
}
