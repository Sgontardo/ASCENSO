using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>
/// Contexto vigente de una persona según el servicio de autorización del Área 7 (D-A7-08): estado, tipo, permisos,
/// alcance y programas. Se consulta en cada operación (I-T4), sin caché local entre solicitudes.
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
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class RequierePermisoAttribute : Attribute
{
    public RequierePermisoAttribute(params string[] permisos) =>
        Permisos = permisos ?? Array.Empty<string>();

    public IReadOnlyList<string> Permisos { get; }
}

/// <summary>Permisos congelados D-A7-08 que usa el Área 2 (Evaluación y Comité).</summary>
public static class PermisosDeEvaluacion
{
    public const string ConformarComite = nameof(ConformarComite);
    public const string ConfigurarRubrica = nameof(ConfigurarRubrica);
    public const string AsignarEvaluadores = nameof(AsignarEvaluadores);
    public const string CerrarRevision = nameof(CerrarRevision);
    public const string EmitirRanking = nameof(EmitirRanking);
    public const string ResolverCasosLimite = nameof(ResolverCasosLimite);
    public const string EvaluarPostulaciones = nameof(EvaluarPostulaciones);
    public const string VerDatosSocioeconomicos = nameof(VerDatosSocioeconomicos);
}

public static class AutorizacionErrors
{
    public static readonly Error NoDisponible = Error.AutorizacionNoDisponible;
}
