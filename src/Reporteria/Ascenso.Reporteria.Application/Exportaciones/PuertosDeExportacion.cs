using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Exportaciones;

namespace Ascenso.Reporteria.Application.Exportaciones;

public interface IExportacionesRepository
{
    void Agregar(ExportacionParaAuditoria exportacion);
    Task<ExportacionParaAuditoria?> ObtenerAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> PendientesAsync(int maximo, CancellationToken ct = default);
    Task<IReadOnlyList<ExportacionParaAuditoria>> DeAsync(UsuarioId solicitante, int maximo, CancellationToken ct = default);
}

/// <summary>Fechas de un periodo académico según el calendario del Área 7 (HU-78).</summary>
public interface ICalendarioAcademico
{
    Task<Result<RangoDelPeriodo>> PeriodoAsync(string codigo, CancellationToken ct = default);

    /// <summary>El periodo actual (HU-69 lo usa cuando no se elige ninguno).</summary>
    Task<Result<RangoDelPeriodo>> PeriodoActualAsync(CancellationToken ct = default);

    /// <summary>Todos los periodos, ordenados por inicio (para agrupar por periodo).</summary>
    Task<Result<IReadOnlyList<RangoDelPeriodo>>> PeriodosAsync(CancellationToken ct = default);
}

/// <summary>Con el id del periodo en el calendario del Área 7, si lo trae (los aportes lo referencian).</summary>
public sealed record RangoDelPeriodo(string Codigo, DateOnly Inicio, DateOnly Fin, Guid? Id = null);

/// <summary>
/// Datos financieros y documentales que Reportería proyecta de los eventos de Programas, Desembolsos y Evaluación
/// (nunca lee sus tablas). Destinatarios y cuentas llegan ya enmascarados desde Desembolsos.
/// </summary>
public interface IDatosDeAuditoria
{
    Task<ConteosDeAuditoria> ContarAsync(FiltrosDeAuditoria filtros, CancellationToken ct = default);
    Task<DatosDelPaquete> LeerAsync(FiltrosDeAuditoria filtros, CancellationToken ct = default);
}

public static class TiposDeDocumento
{
    public const string Comprobante = "ComprobanteDeDesembolso";
    public const string CartaDeOtorgamiento = "CartaDeOtorgamiento";
    public const string Convenio = "ConvenioConUniversidad";
    public const string ActaDelComite = "ActaDelComite";
    public const string CasoLimite = "CasoLimiteDelComite";

    public static IReadOnlyList<string> Todos { get; } = new[] { Comprobante, CartaDeOtorgamiento, Convenio, ActaDelComite, CasoLimite };
}

public sealed record ConteosDeAuditoria(int Desembolsos, int Aportes, IReadOnlyDictionary<string, int> DocumentosPorTipo)
{
    public bool TieneMovimientos => Desembolsos > 0 || Aportes > 0;
    public int Documentos => DocumentosPorTipo.Values.Sum();
}

public sealed record ResumenDePrograma(
    Guid ProgramaId, decimal? PresupuestoTotal, decimal? Comprometido, decimal? Desembolsado, decimal? Disponible,
    DateTimeOffset? ActualizadoEn, decimal AportadoEnElRango, decimal DesembolsadoEnElRango, decimal DevueltoEnElRango);

public sealed record DesembolsoDeAuditoria(
    Guid DesembolsoId, Guid? ProgramaId, Guid BecaId, DateTimeOffset PagadoEn, decimal Monto, string Moneda, string Referencia,
    string DestinatarioTipo, Guid DestinatarioId, string? CuentaEnmascarada, decimal MontoDevuelto);

public sealed record AporteDeAuditoria(
    Guid AporteId, Guid ProgramaId, Guid? DonanteId, DateTimeOffset RegistradoEn, decimal Monto, Guid? AjusteDe, string? Justificacion);

public sealed record DocumentoDeSoporte(string Tipo, Guid ReferenciaId, Guid? ProgramaId, DateTimeOffset Fecha, string Descripcion);

public sealed record DatosDelPaquete(
    IReadOnlyList<ResumenDePrograma> Resumen, IReadOnlyList<DesembolsoDeAuditoria> Desembolsos, IReadOnlyList<AporteDeAuditoria> Aportes,
    IReadOnlyList<DocumentoDeSoporte> Documentos);

/// <summary>Descarga un documento de soporte desde el servicio de archivos de su área.</summary>
public interface IRecuperadorDeDocumentos
{
    Task<Result<ArchivoDeDocumento>> ObtenerAsync(DocumentoDeSoporte documento, CancellationToken ct = default);
}

public sealed record ArchivoDeDocumento(string Nombre, byte[] Contenido);

/// <summary>Arma el ZIP: resumen en CSV y PDF, desembolsos, aportes, documentos y faltantes.</summary>
public interface IGeneradorDePaqueteDeAuditoria
{
    byte[] Generar(ContenidoDelPaquete contenido);
}

public sealed record ContenidoDelPaquete(
    Guid ExportacionId, FiltrosDeAuditoria Filtros, DateTimeOffset GeneradoEn, DatosDelPaquete Datos,
    IReadOnlyList<(DocumentoDeSoporte Documento, ArchivoDeDocumento Archivo)> Archivos, IReadOnlyList<DocumentoFaltante> Faltantes);

/// <summary>Dónde queda el paquete hasta que vence su enlace.</summary>
public interface IAlmacenDePaquetes
{
    Task<Result> GuardarAsync(Guid exportacionId, byte[] contenido, CancellationToken ct = default);
    Task<Result<byte[]?>> ObtenerAsync(Guid exportacionId, CancellationToken ct = default);
    Task<Result> EliminarAsync(Guid exportacionId, CancellationToken ct = default);
}

public interface IPoliticaDeExportacion
{
    /// <summary>Cuánto dura el enlace de descarga (7 días por defecto).</summary>
    TimeSpan VigenciaDelEnlace { get; }
}

public static class CalendarioErrors
{
    public static readonly Error PeriodoDesconocido =
        new("Validacion.PeriodoDesconocido", "El periodo académico no existe en el calendario.");
    public static readonly Error NoDisponible = new("Integracion.CalendarioNoDisponible",
        "No se pudo consultar el calendario académico; inténtelo más tarde.");
    public static readonly Error SinPeriodoActual =
        new("Validacion.SinPeriodoActual", "El calendario académico todavía no tiene un periodo actual: elija un periodo.");
}

/// <summary>El paquete nunca lleva datos completos de cuentas ni destinatarios (CA-72.4).</summary>
public static class DatosProtegidos
{
    public static string Destinatario(string tipo, Guid id) => $"{tipo} ****{id.ToString("N")[^4..]}";

    /// <summary>Solo los últimos 4 dígitos, venga como venga la cuenta.</summary>
    public static string? Cuenta(string? cuenta)
    {
        var digitos = new string((cuenta ?? string.Empty).Where(char.IsDigit).ToArray());
        return digitos.Length == 0 ? null : "****" + digitos[^Math.Min(4, digitos.Length)..];
    }
}
