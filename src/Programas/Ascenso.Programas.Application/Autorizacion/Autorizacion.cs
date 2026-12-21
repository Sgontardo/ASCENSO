using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Application.Autorizacion;

/// <summary>
/// Contexto vigente de una persona según el servicio de autorización del Área 7 (D-A7-08): estado, tipo,
/// permisos, alcance y programas. Se consulta en cada operación (I-T4), sin caché entre solicitudes.
/// </summary>
public sealed record ContextoDeAutorizacion(
    Guid UsuarioId,
    bool Activo,
    string Tipo,
    IReadOnlySet<string> Permisos,
    string Alcance,
    IReadOnlySet<Guid> Programas)
{
    public bool Tiene(string permiso) => Activo && Permisos.Contains(permiso);

    /// <summary>Semántica OR: basta con tener uno de los permisos aceptados por la operación.</summary>
    public bool TieneAlguno(IReadOnlyCollection<string> permisos) =>
        Activo && permisos.Any(p => Permisos.Contains(p));

    public bool TieneAccesoAlPrograma(Guid programaId) =>
        Activo && (string.Equals(Alcance, "Todos", StringComparison.OrdinalIgnoreCase)
                   || Programas.Contains(programaId));
}

/// <summary>Puerto de salida hacia el servicio de autorización del Área 7 (HU-77, D-A7-08).</summary>
public interface IAutorizacion
{
    /// <summary>
    /// Contexto vigente de la persona, o <c>null</c> si el servicio no está disponible (fail-closed: HTTP 503).
    /// </summary>
    Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default);
}

/// <summary>
/// Marca un comando o consulta de la aplicación con los permisos D-A7-08 que lo habilitan (semántica OR).
/// Lo verifica <c>AutorizacionBehavior</c> antes de ejecutar el handler.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class RequierePermisoAttribute : Attribute
{
    public RequierePermisoAttribute(params string[] permisos) =>
        Permisos = permisos ?? Array.Empty<string>();

    public IReadOnlyList<string> Permisos { get; }
}

/// <summary>Permisos congelados D-A7-08 que consume el Área 3 (Programas).</summary>
public static class PermisosDeProgramas
{
    public const string RegistrarProgramas = nameof(RegistrarProgramas);
    public const string AprobarProgramas = nameof(AprobarProgramas);
    public const string RegistrarDonantesYAportes = nameof(RegistrarDonantesYAportes);
    public const string RegistrarConvenios = nameof(RegistrarConvenios);
    public const string ConfigurarProgramas = nameof(ConfigurarProgramas);
    public const string EmitirOfertas = nameof(EmitirOfertas);
    public const string RevisarCompromisos = nameof(RevisarCompromisos);
    public const string VerConsolidadoInstitucional = nameof(VerConsolidadoInstitucional);
    public const string ConsultarBitacora = nameof(ConsultarBitacora);
}

public static class AutorizacionErrors
{
    public static readonly Error NoDisponible = new("Integracion.AutorizacionNoDisponible",
        "No se pudo verificar su acceso con el servicio de autorización; inténtelo más tarde.");

    public static readonly Error AutorizacionNoDisponible = NoDisponible;
}
