namespace Ascenso.GestionDeBecas.Domain.Comun;

/// <summary>
/// Error esperado del negocio, con un código estable y un mensaje legible para la persona usuaria.
/// Los errores esperados viajan dentro de un <see cref="Result"/>, no como excepciones.
/// </summary>
public sealed record Error(string Codigo, string Mensaje)
{
    /// <summary>Ausencia de error (solo para resultados exitosos).</summary>
    public static readonly Error Ninguno = new(string.Empty, string.Empty);

    /// <summary>La persona no tiene permiso o alcance para la operación (se traduce a HTTP 403).</summary>
    public static readonly Error AccesoDenegado =
        new("General.AccesoDenegado", "No tiene permiso para realizar esta operación.");

    /// <summary>Datos de entrada inválidos (se traduce a HTTP 400).</summary>
    public static Error Validacion(string mensaje) => new("Validacion.Datos", mensaje);

    /// <summary>El recurso solicitado no existe o no es accesible (se traduce a HTTP 404).</summary>
    public static Error NoEncontrado(string mensaje) => new("General.NoEncontrado", mensaje);

    /// <summary>Conflicto de estado o concurrencia optimista (se traduce a HTTP 409).</summary>
    public static Error Conflicto(string mensaje) => new("Concurrencia.Conflicto", mensaje);

    public override string ToString() => $"{Codigo}: {Mensaje}";
}
