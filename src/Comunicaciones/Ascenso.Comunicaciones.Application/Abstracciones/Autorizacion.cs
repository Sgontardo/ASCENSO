using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Application.Abstracciones;

/// <summary>
/// Permisos y alcance vigentes de una persona según el servicio de autorización del Área 7 (HU-76 / HU-77).
/// Comunicaciones no decide por el nombre del rol del JWT: pregunta qué permisos tiene, de qué tipo es, sobre qué
/// programas y con quién tiene conflicto o es alterno (I-T4: se consulta en cada operación, sin caché local).
/// </summary>
public interface IAutorizacion
{
    Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default);
}

/// <summary>Lo que responde el Área 7: si la cuenta está activa, su tipo, permisos, alcance y conflictos/alternos.</summary>
public sealed record ContextoDeAcceso(
    bool Activo,
    string? Tipo,
    IReadOnlySet<string> Permisos,
    bool Todos,
    IReadOnlyList<Guid> Programas,
    IReadOnlySet<Guid>? PersonasConConflicto = null,
    IReadOnlySet<Guid>? PostulantesComoAlterno = null)
{
    public static ContextoDeAcceso SinAcceso { get; } =
        new(false, null, new HashSet<string>(), false, Array.Empty<Guid>());

    public bool Tiene(string permiso) => Activo && Permisos.Contains(permiso);

    public bool CubrePrograma(Guid programaId) => Activo && (Todos || Programas.Contains(programaId));
}

/// <summary>Los permisos del catálogo del Área 7 (HU-76) que usa Comunicaciones.</summary>
public static class PermisosDeComunicaciones
{
    public const string ConfigurarComunicacionesDelPrograma = nameof(ConfigurarComunicacionesDelPrograma);
    public const string ResponderConsultas = nameof(ResponderConsultas);
}

public static class AutorizacionErrors
{
    public static readonly Error NoDisponible = new("Integracion.AutorizacionNoDisponible",
        "No se pudo verificar su acceso con el servicio de autorización; inténtelo más tarde.");
}
