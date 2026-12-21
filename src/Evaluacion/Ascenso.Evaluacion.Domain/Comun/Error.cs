namespace Ascenso.Evaluacion.Domain.Comun;

/// <summary>
/// Error esperado del negocio, con un código estable (p. ej. "Comite.MiembroNoActivo") y una descripción
/// legible para la persona usuaria. Los errores esperados viajan dentro de un <see cref="Result"/>,
/// no como excepciones (D-A2-02).
/// </summary>
public sealed record Error(string Codigo, string Descripcion)
{
    /// <summary>Ausencia de error (solo para resultados exitosos).</summary>
    public static readonly Error Ninguno = new(string.Empty, string.Empty);

    /// <summary>La persona no tiene permiso o alcance para la operación (se traduce a HTTP 403).</summary>
    public static readonly Error AccesoDenegado =
        new("General.AccesoDenegado", "No tiene permiso para realizar esta operación.");

    /// <summary>
    /// No se pudo verificar el acceso contra el servicio de autorización del Área 7 (fail-closed, HTTP 503).
    /// </summary>
    public static readonly Error AutorizacionNoDisponible = new("Integracion.AutorizacionNoDisponible",
        "No se pudo verificar su acceso con el servicio de autorización; inténtelo más tarde.");

    /// <summary>Otra persona modificó el mismo caso al mismo tiempo (se traduce a HTTP 409).</summary>
    public static readonly Error ConflictoDeConcurrencia =
        new("Concurrencia.Conflicto", "El caso fue modificado por otra persona. Vuelva a intentarlo.");

    /// <summary>Datos de entrada inválidos (se traduce a HTTP 400).</summary>
    public static Error Validacion(string descripcion) => new("Validacion.Datos", descripcion);

    public override string ToString() => $"{Codigo}: {Descripcion}";
}
