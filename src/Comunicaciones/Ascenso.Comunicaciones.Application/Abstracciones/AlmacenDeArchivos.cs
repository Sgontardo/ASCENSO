using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Application.Abstracciones;

/// <summary>
/// Almacén externo de archivos binarios (Firebase Storage en producción; memoria solo en Development). Los fallos de
/// configuración, credenciales o red se reportan con <see cref="AlmacenDeArchivosErrors.NoDisponible"/> (HTTP 503).
/// </summary>
public interface IAlmacenDeArchivos
{
    Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default);
    Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default);
    Task<Result> EliminarAsync(string ruta, CancellationToken ct = default);
}

public static class AlmacenDeArchivosErrors
{
    public static readonly Error NoDisponible = new("Integracion.AlmacenDeArchivosNoDisponible",
        "El almacén de archivos no está disponible. Intente nuevamente más tarde.");
}
