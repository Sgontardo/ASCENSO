namespace Ascenso.Reporteria.Domain.Bitacora;

/// <summary>
/// Acciones que exigen justificación en la bitácora (RN-03; lista de docs/ddd/area-6/18-trazabilidad-reglas.md §3)
/// y acciones propias de la auditoría.
/// </summary>
public static class CatalogoDeAcciones
{
    public const string IntentoDeAlteracion = "IntentoDeAlteracionDeBitacora";
    public const string IntegridadComprometida = "IntegridadDeBitacoraComprometida";
    public const string BitacoraExportada = nameof(BitacoraExportada);

    private static readonly HashSet<string> ConJustificacion = new(StringComparer.Ordinal)
    {
        // Área 7
        "UsuarioDesactivado", "ConflictoDeInteresDeclarado", "ResponsableReasignado",
        // Área 3
        "AporteAjustado",
        // Áreas 1 a 5
        "ResultadoNoElegibleAnulado", "ExcepcionDeEvaluadorUnicoAutorizada", "CasoLimiteResuelto",
        "DiscrepanciaResuelta", "BecaSuspendida", "BecaRevocada", "BecaReactivada", "ConsecuenciaAjustada",
        "ConsecuenciaDescartada", "RenovacionRechazada", "PausaRechazada", "SolicitudTardiaAutorizada",
        "DocumentoRechazado", "CompromisoRechazado", "ProgramaDeBecaDevuelto"
    };

    public static bool ExigeJustificacion(string accion) => ConJustificacion.Contains(accion);

    public static IReadOnlyCollection<string> QueExigenJustificacion => ConJustificacion;
}
