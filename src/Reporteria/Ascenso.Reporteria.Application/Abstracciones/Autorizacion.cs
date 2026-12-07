using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Application.Abstracciones;

/// <summary>
/// Permisos y alcance vigentes de una persona según el servicio de autorización del Área 7 (HU-77). Reportería no
/// decide por rol: pregunta qué permisos tiene el usuario y sobre qué programas.
/// </summary>
public interface IAutorizacion
{
    Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default);
}

/// <summary>Lo que el Área 7 responde: si la cuenta está activa, sus permisos y si ve todo o solo unos programas.</summary>
public sealed record ContextoDeAcceso(bool Activo, IReadOnlySet<string> Permisos, bool Todos, IReadOnlyList<Guid> Programas)
{
    public static ContextoDeAcceso SinAcceso { get; } =
        new(false, new HashSet<string>(), false, Array.Empty<Guid>());

    public bool Tiene(string permiso) => Activo && Permisos.Contains(permiso);
}

/// <summary>Los permisos del catálogo del Área 7 (HU-76) que usa este servicio.</summary>
public static class PermisosDeReporteria
{
    public const string ConsultarBitacora = nameof(ConsultarBitacora);
    public const string ExportarParaAuditoria = nameof(ExportarParaAuditoria);
    public const string GenerarReporteDeImpacto = nameof(GenerarReporteDeImpacto);
    public const string VerConsolidadoInstitucional = nameof(VerConsolidadoInstitucional);
    public const string VerPanelDeIndicadores = nameof(VerPanelDeIndicadores);
}

public static class AutorizacionErrors
{
    public static readonly Error NoDisponible = new("Integracion.AutorizacionNoDisponible",
        "No se pudo verificar su acceso con el servicio de autorización; inténtelo más tarde.");
}
