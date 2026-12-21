using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Application.Abstracciones;

/// <summary>
/// Permisos y alcance vigentes de una persona según el servicio de autorización del Área 7 (HU-76 / HU-77).
/// Se consulta en cada operación, sin caché local (I-T4): no se decide por el nombre del rol del JWT.
/// </summary>
public interface IAutorizacion
{
    Task<Result<ContextoDeAutorizacion>> ObtenerAsync(Guid usuarioId, string rol, CancellationToken ct = default);
}

public sealed record ContextoDeAutorizacion(
    bool Activo,
    string? Tipo,
    IReadOnlySet<string> Permisos,
    bool AlcanceTodos,
    IReadOnlySet<Guid> Programas)
{
    public static ContextoDeAutorizacion SinAcceso { get; } = new(
        false,
        null,
        new HashSet<string>(StringComparer.Ordinal),
        false,
        new HashSet<Guid>());

    public bool Tiene(string permiso) => Activo && Permisos.Contains(permiso);

    public bool CubrePrograma(Guid programaId) => Activo && (AlcanceTodos || Programas.Contains(programaId));
}

/// <summary>Permisos del catálogo del Área 7 (HU-76) que consume Postulaciones.</summary>
public static class PermisosDePostulaciones
{
    public const string VerificarPostulaciones = nameof(VerificarPostulaciones);
    public const string AnularResultadoNoElegible = nameof(AnularResultadoNoElegible);
    public const string PublicarConvocatorias = nameof(PublicarConvocatorias);
    public const string VerDatosSocioeconomicos = nameof(VerDatosSocioeconomicos);
    public const string DeclararConflictoDeInteres = nameof(DeclararConflictoDeInteres);
}

public static class AutorizacionErrors
{
    public static readonly Error NoDisponible = Error.ServicioNoDisponible(
        "Area7.AutorizacionNoDisponible",
        "No se pudo verificar su acceso con el servicio de autorización; inténtelo más tarde.");

    public static readonly Error SinPermiso = Error.Prohibido(
        "Autorizacion.SinPermiso",
        "No tiene permiso para esta operación.");
}

public static class ContextoDeUsuarioAutorizacion
{
    /// <summary>Rol representativo del JWT para consultar el contexto de autorización en el Área 7.</summary>
    public static string RolParaAutorizacion(this IContextoDeUsuario usuario)
    {
        var roles = usuario.Roles ?? Array.Empty<string>();
        if (roles.Contains("Direccion", StringComparer.Ordinal)) return "Direccion";
        if (roles.Contains("AdministradorFinanciero", StringComparer.Ordinal)) return "AdministradorFinanciero";
        if (roles.Contains("MiembroDelComite", StringComparer.Ordinal)) return "MiembroDelComite";
        if (roles.Contains("PersonalInterno", StringComparer.Ordinal)) return "PersonalInterno";
        if (roles.Contains("Coordinador", StringComparer.Ordinal)
            || roles.Contains("Coordinador de programa", StringComparer.Ordinal)
            || usuario.EsCoordinador)
            return "Coordinador";
        return roles.FirstOrDefault() ?? string.Empty;
    }
}
