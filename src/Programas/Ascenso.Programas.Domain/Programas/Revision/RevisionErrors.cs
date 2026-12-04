using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Errores tipados de la revisión de la Dirección (HU-28, revision-estados-bitacora.spec.md §2).
/// </summary>
public static class RevisionErrors
{
    public const string CodigoNoEstaPendiente = "Revision.NoEstaPendiente";
    public const string CodigoVersionDesactualizada = "Revision.VersionDesactualizada";

    /// <summary>El programa no está Pendiente de aprobación (incluye una decisión repetida).</summary>
    public static Error NoEstaPendiente(EstadoPrograma estadoActual) => new(CodigoNoEstaPendiente,
        $"Solo se aprueba o devuelve un programa Pendiente de aprobación; el programa está {estadoActual}.");

    /// <summary>La Dirección decidió sobre una versión del programa que ya cambió: debe recargar el resumen.</summary>
    public static Error VersionDesactualizada(int versionRevisada, int versionActual) => new(CodigoVersionDesactualizada,
        $"El programa cambió mientras se revisaba (versión revisada {versionRevisada}, versión actual {versionActual}). Recargue el resumen.");

    public static readonly Error ObservacionesRequeridas = new("Revision.ObservacionesRequeridas",
        "Para devolver el programa hay que escribir las observaciones.");

    public static readonly Error ObservacionesDemasiadoLargas = new("Revision.ObservacionesDemasiadoLargas",
        "Las observaciones no pueden superar 2.000 caracteres.");

    public static readonly Error ComentarioDemasiadoLargo = new("Revision.ComentarioDemasiadoLargo",
        "El comentario de la aprobación no puede superar 2.000 caracteres.");
}
