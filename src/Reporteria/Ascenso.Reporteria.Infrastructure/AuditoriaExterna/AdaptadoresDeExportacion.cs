using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Exportaciones;
using Ascenso.Reporteria.Infrastructure.Bitacora;
using Ascenso.Reporteria.Infrastructure.Contexto;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Reporteria.Infrastructure.AuditoriaExterna;

internal sealed class ExportacionesRepository : IExportacionesRepository
{
    private readonly ReporteriaDbContext _db;

    public ExportacionesRepository(ReporteriaDbContext db) => _db = db;

    public void Agregar(ExportacionParaAuditoria exportacion) => _db.Exportaciones.Add(exportacion);

    public Task<ExportacionParaAuditoria?> ObtenerAsync(Guid id, CancellationToken ct = default) =>
        _db.Exportaciones.SingleOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(int maximo, CancellationToken ct = default) =>
        await _db.Exportaciones.AsNoTracking().Where(e => e.Estado == EstadoDeExportacion.Solicitada)
            .OrderBy(e => e.SolicitadaEn).Select(e => e.Id).Take(maximo).ToListAsync(ct);

    public async Task<IReadOnlyList<ExportacionParaAuditoria>> DeAsync(UsuarioId solicitante, int maximo, CancellationToken ct = default) =>
        await _db.Exportaciones.AsNoTracking().Where(e => e.SolicitanteId == solicitante)
            .OrderByDescending(e => e.SolicitadaEn).Take(maximo).ToListAsync(ct);
}

/// <summary>
/// El paquete ZIP vive en Firebase Storage (<c>reporteria/auditoria/{exportacionId}.zip</c>) hasta que vence su enlace;
/// la descarga se entrega por la API del propio servicio, que valida quién lo pide y que el enlace no venció.
/// </summary>
internal sealed class AlmacenDePaquetesEnAlmacen : IAlmacenDePaquetes
{
    private readonly IAlmacenDeArchivos _almacen;

    public AlmacenDePaquetesEnAlmacen(IAlmacenDeArchivos almacen) => _almacen = almacen;

    public static string Clave(Guid exportacionId) => $"reporteria/auditoria/{exportacionId:D}.zip";

    public Task<Result> GuardarAsync(Guid exportacionId, byte[] contenido, CancellationToken ct = default) =>
        _almacen.GuardarAsync(Clave(exportacionId), contenido, "application/zip", ct);

    public Task<Result<byte[]?>> ObtenerAsync(Guid exportacionId, CancellationToken ct = default) =>
        _almacen.LeerAsync(Clave(exportacionId), ct);

    public Task<Result> EliminarAsync(Guid exportacionId, CancellationToken ct = default) =>
        _almacen.EliminarAsync(Clave(exportacionId), ct);
}

internal sealed class PoliticaDeExportacionDesdeConfiguracion : IPoliticaDeExportacion
{
    public const string ClaveDias = "Exportacion:DiasDeVigencia";

    public PoliticaDeExportacionDesdeConfiguracion(IConfiguration configuracion) =>
        VigenciaDelEnlace = configuracion.GetValue<int?>(ClaveDias) is { } dias && dias > 0
            ? TimeSpan.FromDays(dias) : ExportacionParaAuditoria.VigenciaPorDefecto;

    public TimeSpan VigenciaDelEnlace { get; }
}

/// <summary>
/// ZIP del paquete: LEEME, resumen financiero (CSV y PDF), desembolsos, aportes, documentos por tipo y faltantes.
/// Solo usa datos ya protegidos: destinatario enmascarado y cuenta con sus últimos 4 dígitos (CA-72.4).
/// </summary>
internal sealed class GeneradorDePaqueteZip : IGeneradorDePaqueteDeAuditoria
{
    public byte[] Generar(ContenidoDelPaquete c)
    {
        using var salida = new MemoryStream();
        using (var zip = new ZipArchive(salida, ZipArchiveMode.Create, leaveOpen: true))
        {
            Agregar(zip, "LEEME.txt", Encoding.UTF8.GetBytes(Leeme(c)));
            Agregar(zip, "resumen-financiero.csv", ArchivoCsv.Crear(
                new[] { "Programa", "Presupuesto total", "Comprometido", "Desembolsado", "Disponible", "Presupuesto al",
                    "Aportes del rango", "Desembolsado en el rango", "Devuelto en el rango" },
                c.Datos.Resumen.Select(r => new[]
                {
                    Programa(r.ProgramaId), Monto(r.PresupuestoTotal), Monto(r.Comprometido), Monto(r.Desembolsado), Monto(r.Disponible),
                    r.ActualizadoEn is { } a ? Fecha(a) : null, Monto(r.AportadoEnElRango), Monto(r.DesembolsadoEnElRango),
                    Monto(r.DevueltoEnElRango)
                })));
            Agregar(zip, "resumen-financiero.pdf", PdfDeTexto.Crear(ResumenEnTexto(c)));
            Agregar(zip, "desembolsos.csv", ArchivoCsv.Crear(
                new[] { "Fecha de pago", "Programa", "Beca", "Desembolso", "Monto", "Moneda", "Referencia", "Destinatario", "Cuenta", "Devuelto" },
                c.Datos.Desembolsos.Select(d => new[]
                {
                    Fecha(d.PagadoEn), d.ProgramaId?.ToString(), d.BecaId.ToString(), d.DesembolsoId.ToString(), Monto(d.Monto), d.Moneda,
                    d.Referencia, DatosProtegidos.Destinatario(d.DestinatarioTipo, d.DestinatarioId), DatosProtegidos.Cuenta(d.CuentaEnmascarada),
                    Monto(d.MontoDevuelto)
                })));
            Agregar(zip, "aportes.csv", ArchivoCsv.Crear(
                new[] { "Fecha", "Programa", "Donante", "Aporte", "Monto", "Ajuste de", "Justificación del ajuste" },
                c.Datos.Aportes.Select(a => new[]
                {
                    Fecha(a.RegistradoEn), a.ProgramaId.ToString(), a.DonanteId?.ToString(), a.AporteId.ToString(), Monto(a.Monto),
                    a.AjusteDe?.ToString(), a.Justificacion
                })));
            foreach (var (documento, archivo) in c.Archivos)
                Agregar(zip, $"documentos/{documento.Tipo}/{documento.ReferenciaId:N}-{Limpio(archivo.Nombre)}", archivo.Contenido);
            if (c.Faltantes.Count > 0)
                Agregar(zip, "faltantes.csv", ArchivoCsv.Crear(new[] { "Tipo", "Referencia", "Motivo" },
                    c.Faltantes.Select(f => new[] { f.Tipo, f.Referencia, f.Motivo })));
        }
        return salida.ToArray();
    }

    private static string Leeme(ContenidoDelPaquete c)
    {
        var texto = new StringBuilder();
        texto.AppendLine("Paquete de auditoría externa de la Fundación (ASCENSO)");
        texto.AppendLine($"Exportación: {c.ExportacionId}");
        texto.AppendLine($"Generado: {Fecha(c.GeneradoEn)} (hora de Venezuela)");
        texto.AppendLine($"Programa: {(c.Filtros.ProgramaId is { } p ? p.ToString() : "todos")}");
        texto.AppendLine(c.Filtros.Periodo is { } periodo
            ? $"Periodo: {periodo} ({c.Filtros.Desde:yyyy-MM-dd} a {c.Filtros.Hasta:yyyy-MM-dd})"
            : $"Rango: {c.Filtros.Desde:yyyy-MM-dd} a {c.Filtros.Hasta:yyyy-MM-dd}");
        texto.AppendLine($"Desembolsos: {c.Datos.Desembolsos.Count} · Aportes: {c.Datos.Aportes.Count} · Documentos incluidos: {c.Archivos.Count} · Faltantes: {c.Faltantes.Count}");
        texto.AppendLine();
        texto.AppendLine("Los destinatarios aparecen enmascarados y las cuentas solo con sus últimos 4 dígitos. El paquete no contiene");
        texto.AppendLine("datos socioeconómicos de postulantes. Los documentos que no se pudieron recuperar están en faltantes.csv.");
        return texto.ToString();
    }

    private static List<string> ResumenEnTexto(ContenidoDelPaquete c)
    {
        var lineas = new List<string>
        {
            "Resumen financiero para auditoría externa",
            $"Del {c.Filtros.Desde:dd/MM/yyyy} al {c.Filtros.Hasta:dd/MM/yyyy}{(c.Filtros.Periodo is { } p ? $" (periodo {p})" : "")} · generado {Fecha(c.GeneradoEn)}",
            ""
        };
        foreach (var r in c.Datos.Resumen)
        {
            lineas.Add($"Programa {Programa(r.ProgramaId)}");
            lineas.Add($"    Presupuesto total {Monto(r.PresupuestoTotal) ?? "-"} · comprometido {Monto(r.Comprometido) ?? "-"} · desembolsado {Monto(r.Desembolsado) ?? "-"} · disponible {Monto(r.Disponible) ?? "-"}");
            lineas.Add($"    En el rango: aportes {Monto(r.AportadoEnElRango)} · desembolsado {Monto(r.DesembolsadoEnElRango)} · devuelto {Monto(r.DevueltoEnElRango)}");
        }
        return lineas;
    }

    private static void Agregar(ZipArchive zip, string nombre, byte[] contenido)
    {
        var entrada = zip.CreateEntry(nombre, CompressionLevel.Optimal);
        using var flujo = entrada.Open();
        flujo.Write(contenido);
    }

    private static string Programa(Guid id) => id == Guid.Empty ? "sin programa identificado" : id.ToString();

    private static string? Monto(decimal? monto) => monto?.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Fecha(DateTimeOffset fecha) =>
        fecha.ToOffset(TimeSpan.FromHours(-4)).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string Limpio(string nombre)
    {
        var limpio = new string(Path.GetFileName(nombre).Select(ch => char.IsLetterOrDigit(ch) || ch is '.' or '-' or '_' ? ch : '_').ToArray());
        return string.IsNullOrWhiteSpace(limpio) ? "documento" : limpio;
    }
}

/// <summary>Calendario del Área 7: <c>GET {AREA7_CALENDARIO_URL}/api/calendario/periodos/por-codigo/{codigo}</c>.</summary>
internal sealed class CalendarioAcademicoHttp : ICalendarioAcademico
{
    public const string ClaveUrl = "AREA7_CALENDARIO_URL";

    private readonly HttpClient _http;
    private readonly ILogger<CalendarioAcademicoHttp> _logger;

    public CalendarioAcademicoHttp(HttpClient http, ILogger<CalendarioAcademicoHttp> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<Result<RangoDelPeriodo>> PeriodoAsync(string codigo, CancellationToken ct = default)
    {
        try
        {
            using var respuesta = await _http.GetAsync($"api/calendario/periodos/por-codigo/{Uri.EscapeDataString(codigo)}", ct);
            if (respuesta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) return CalendarioErrors.PeriodoDesconocido;
            respuesta.EnsureSuccessStatusCode();
            var periodo = await respuesta.Content.ReadFromJsonAsync<PeriodoRemoto>(cancellationToken: ct);
            return periodo is null ? CalendarioErrors.PeriodoDesconocido : new RangoDelPeriodo(periodo.Codigo, periodo.FechaInicio, periodo.FechaFin, periodo.Id);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                   && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo consultar el periodo {Codigo} en el calendario académico.", codigo);
            return CalendarioErrors.NoDisponible;
        }
    }

    public async Task<Result<RangoDelPeriodo>> PeriodoActualAsync(CancellationToken ct = default)
    {
        try
        {
            using var respuesta = await _http.GetAsync("api/calendario/periodo-actual", ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound) return CalendarioErrors.SinPeriodoActual;
            respuesta.EnsureSuccessStatusCode();
            var periodo = await respuesta.Content.ReadFromJsonAsync<PeriodoRemoto>(cancellationToken: ct);
            return periodo is null ? CalendarioErrors.SinPeriodoActual : ARango(periodo);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                   && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo consultar el periodo actual en el calendario académico.");
            return CalendarioErrors.NoDisponible;
        }
    }

    public async Task<Result<IReadOnlyList<RangoDelPeriodo>>> PeriodosAsync(CancellationToken ct = default)
    {
        try
        {
            var periodos = await _http.GetFromJsonAsync<List<PeriodoRemoto>>("api/calendario/periodos", ct) ?? new List<PeriodoRemoto>();
            return periodos.Select(ARango).OrderBy(p => p.Inicio).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                   && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudieron consultar los periodos del calendario académico.");
            return CalendarioErrors.NoDisponible;
        }
    }

    private static RangoDelPeriodo ARango(PeriodoRemoto p) => new(p.Codigo, p.FechaInicio, p.FechaFin, p.Id);

    private sealed record PeriodoRemoto(string Codigo, DateOnly FechaInicio, DateOnly FechaFin, Guid? Id);
}

/// <summary>Solo Development y pruebas: AAAA-1 es enero a junio y AAAA-2 julio a diciembre.</summary>
public sealed class CalendarioAcademicoSimulado : ICalendarioAcademico
{
    public const string ClaveUsar = "Calendario:UsarSimulado";

    public Task<Result<RangoDelPeriodo>> PeriodoAsync(string codigo, CancellationToken ct = default)
    {
        var partes = codigo.Split('-');
        if (partes.Length != 2 || !int.TryParse(partes[0], out var anio) || anio is < 2000 or > 2100 || partes[1] is not ("1" or "2"))
            return Task.FromResult(Result.Fallo<RangoDelPeriodo>(CalendarioErrors.PeriodoDesconocido));
        var rango = partes[1] == "1"
            ? new RangoDelPeriodo(codigo, new DateOnly(anio, 1, 1), new DateOnly(anio, 6, 30))
            : new RangoDelPeriodo(codigo, new DateOnly(anio, 7, 1), new DateOnly(anio, 12, 31));
        return Task.FromResult(Result.Exito(rango));
    }

    public Task<Result<RangoDelPeriodo>> PeriodoActualAsync(CancellationToken ct = default)
    {
        var hoy = DateTime.UtcNow.AddHours(-4);
        return PeriodoAsync($"{hoy.Year}-{(hoy.Month <= 6 ? 1 : 2)}", ct);
    }

    public Task<Result<IReadOnlyList<RangoDelPeriodo>>> PeriodosAsync(CancellationToken ct = default)
    {
        var lista = new List<RangoDelPeriodo>();
        for (var anio = 2024; anio <= DateTime.UtcNow.Year + 1; anio++)
            foreach (var n in new[] { 1, 2 })
                lista.Add(PeriodoAsync($"{anio}-{n}", ct).Result.Valor);
        return Task.FromResult(Result.Exito<IReadOnlyList<RangoDelPeriodo>>(lista));
    }
}

internal sealed class CalendarioAcademicoNoDisponible : ICalendarioAcademico
{
    public Task<Result<RangoDelPeriodo>> PeriodoAsync(string codigo, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<RangoDelPeriodo>(CalendarioErrors.NoDisponible));

    public Task<Result<RangoDelPeriodo>> PeriodoActualAsync(CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<RangoDelPeriodo>(CalendarioErrors.NoDisponible));

    public Task<Result<IReadOnlyList<RangoDelPeriodo>>> PeriodosAsync(CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<IReadOnlyList<RangoDelPeriodo>>(CalendarioErrors.NoDisponible));
}

/// <summary>
/// Mientras las Áreas 2, 3 y 4 no acuerden cómo entregar sus archivos a Reportería, ningún documento se puede
/// recuperar: el paquete se genera igual y todos quedan en la lista de faltantes (FA-2).
/// </summary>
internal sealed class RecuperadorDeDocumentosNoDisponible : IRecuperadorDeDocumentos
{
    public static readonly Error SinContrato = new("Integracion.DocumentoNoDisponible",
        "El área que produjo el documento todavía no lo entrega para auditoría.");

    public Task<Result<ArchivoDeDocumento>> ObtenerAsync(DocumentoDeSoporte documento, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<ArchivoDeDocumento>(SinContrato));
}

/// <summary>
/// Descarga HTTP real de documentos de soporte desde el área que los produjo (Tarea 5.3 / HU-72): enruta por
/// <see cref="TiposDeDocumento"/> hacia Áreas 2, 3 y 4 con JWT M2M (<c>reporteria-auditoria</c>), sanea el nombre
/// de <c>Content-Disposition</c>, reintenta una sola vez ante 5xx o error de red y aplica fail-soft devolviendo
/// errores distinguibles para que el paquete los anote en <c>faltantes.csv</c>.
/// </summary>
internal sealed class RecuperadorDeDocumentosHttp : IRecuperadorDeDocumentos
{
    public const string NombreCliente = "ReporteriaAuditoriaDocumentos";
    public const string ClaveClienteId = "REPORTERIA_AUDITORIA_CLIENT_ID";
    public const string ClaveClienteSecreto = "REPORTERIA_AUDITORIA_CLIENT_SECRET";
    public const string ClaveUrlEvaluacion = "AREA2_EVALUACION_URL";
    public const string ClaveUrlProgramas = "AREA3_PROGRAMAS_URL";
    public const string ClaveUrlDesembolsos = "AREA4_DESEMBOLSOS_URL";

    private static readonly Dictionary<string, string> UrlPorTipo = new(StringComparer.Ordinal)
    {
        [TiposDeDocumento.Comprobante] = ClaveUrlDesembolsos,
        [TiposDeDocumento.CartaDeOtorgamiento] = ClaveUrlProgramas,
        [TiposDeDocumento.Convenio] = ClaveUrlProgramas,
        [TiposDeDocumento.ActaDelComite] = ClaveUrlEvaluacion,
        [TiposDeDocumento.CasoLimite] = ClaveUrlEvaluacion
    };

    private static readonly string[] ClavesUrl = { ClaveUrlEvaluacion, ClaveUrlProgramas, ClaveUrlDesembolsos };

    public static readonly Error NoConfigurado = new("Integracion.DocumentoNoConfigurado",
        "No hay una URL configurada para el tipo de documento.");
    public static readonly Error NoEncontrado = new("Integracion.DocumentoNoEncontrado",
        "El documento no se encontró en el servicio de archivos.");
    public static readonly Error NoAutorizado = new("Integracion.DocumentoNoAutorizado",
        "El servicio de archivos rechazó la descarga del documento.");
    public static readonly Error NoDisponible = new("Integracion.DocumentoNoDisponible",
        "El documento no está disponible temporalmente.");

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<RecuperadorDeDocumentosHttp> _logger;

    public RecuperadorDeDocumentosHttp(HttpClient http, IConfiguration configuracion, ILogger<RecuperadorDeDocumentosHttp> logger)
    {
        _http = http;
        _configuracion = configuracion;
        _logger = logger;
    }

    public static bool TieneAlgunaUrlValida(IConfiguration configuracion) =>
        ClavesUrl.Any(clave => UrlValida(configuracion[clave]) is not null);

    public async Task<Result<ArchivoDeDocumento>> ObtenerAsync(DocumentoDeSoporte documento, CancellationToken ct = default)
    {
        var claveUrl = UrlPorTipo.GetValueOrDefault(documento.Tipo);
        var baseUrl = claveUrl is null ? null : UrlValida(_configuracion[claveUrl]);
        if (baseUrl is null)
        {
            _logger.LogWarning("No hay URL configurada para descargar documentos de tipo {Tipo}.", documento.Tipo);
            return Result.Fallo<ArchivoDeDocumento>(NoConfigurado);
        }

        var destino = $"{baseUrl.TrimEnd('/')}/internos/auditoria/documentos/{documento.ReferenciaId:D}";
        var intentos = 0;
        while (true)
        {
            intentos++;
            try
            {
                using var respuesta = await _http.GetAsync(destino, ct);
                if (respuesta.StatusCode == HttpStatusCode.NotFound)
                    return Result.Fallo<ArchivoDeDocumento>(NoEncontrado);
                if (respuesta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    return Result.Fallo<ArchivoDeDocumento>(NoAutorizado);
                if ((int)respuesta.StatusCode >= 500)
                {
                    if (intentos < 2)
                    {
                        _logger.LogWarning("El área de origen respondió {Estado} al descargar {Referencia}; se reintenta una vez.",
                            (int)respuesta.StatusCode, documento.ReferenciaId);
                        continue;
                    }
                    _logger.LogError("El área de origen respondió {Estado} al descargar {Referencia}.",
                        (int)respuesta.StatusCode, documento.ReferenciaId);
                    return Result.Fallo<ArchivoDeDocumento>(NoDisponible);
                }
                if (!respuesta.IsSuccessStatusCode)
                    return Result.Fallo<ArchivoDeDocumento>(NoDisponible);

                var contenido = await respuesta.Content.ReadAsByteArrayAsync(ct);
                if (contenido.Length == 0)
                    return Result.Fallo<ArchivoDeDocumento>(NoDisponible);
                return Result.Exito(new ArchivoDeDocumento(NombreDeArchivo(respuesta, documento), contenido));
            }
            catch (HttpRequestException ex) when (!ct.IsCancellationRequested)
            {
                if (intentos < 2)
                {
                    _logger.LogWarning(ex, "Error de red al descargar {Referencia}; se reintenta una vez.", documento.ReferenciaId);
                    continue;
                }
                _logger.LogError(ex, "No se pudo descargar el documento {Referencia}.", documento.ReferenciaId);
                return Result.Fallo<ArchivoDeDocumento>(NoDisponible);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested &&
                ex is TaskCanceledException or IOException or NotSupportedException or JsonException)
            {
                _logger.LogError(ex, "No se pudo descargar el documento {Referencia}.", documento.ReferenciaId);
                return Result.Fallo<ArchivoDeDocumento>(NoDisponible);
            }
        }
    }

    private static string NombreDeArchivo(HttpResponseMessage respuesta, DocumentoDeSoporte documento)
    {
        var disposicion = respuesta.Content.Headers.ContentDisposition;
        var nombre = disposicion?.FileNameStar ?? disposicion?.FileName;
        if (!string.IsNullOrWhiteSpace(nombre))
        {
            nombre = nombre.Trim().Trim('"').Replace('\\', '/');
            nombre = Path.GetFileName(nombre);
        }
        if (string.IsNullOrWhiteSpace(nombre))
            nombre = $"{documento.Tipo}{ExtensionDe(respuesta.Content.Headers.ContentType?.MediaType)}";
        return nombre;
    }

    private static string ExtensionDe(string? mediaType) => mediaType?.ToLowerInvariant() switch
    {
        "application/pdf" => ".pdf",
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "text/plain" => ".txt",
        "text/csv" => ".csv",
        "application/zip" => ".zip",
        _ => ".pdf"
    };

    private static string? UrlValida(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || uri.UserInfo.Length != 0)
            return null;
        return uri.AbsoluteUri;
    }
}

/// <summary>Solo Development y pruebas: un texto por documento; los marcados como perdidos fallan (FA-2).</summary>
public sealed class RecuperadorDeDocumentosSimulado : IRecuperadorDeDocumentos
{
    public const string ClaveUsar = "DocumentosDeAuditoria:UsarSimulado";

    private readonly ConcurrentDictionary<Guid, bool> _perdidos = new();

    public void MarcarPerdido(Guid referencia) => _perdidos[referencia] = true;

    public Task<Result<ArchivoDeDocumento>> ObtenerAsync(DocumentoDeSoporte documento, CancellationToken ct = default) =>
        Task.FromResult(_perdidos.ContainsKey(documento.ReferenciaId)
            ? Result.Fallo<ArchivoDeDocumento>(new Error("Integracion.DocumentoNoEncontrado", "El archivo no se encontró en el servicio de archivos."))
            : Result.Exito(new ArchivoDeDocumento($"{documento.Tipo}.txt",
                Encoding.UTF8.GetBytes($"{documento.Descripcion} ({documento.ReferenciaId})"))));
}

/// <summary>
/// Cada minuto genera las exportaciones solicitadas, una por una, sin bloquear la plataforma (CA-72.2), y borra los
/// paquetes cuyo enlace venció hace más de un día.
/// </summary>
public sealed class TrabajoGenerarPaquetesDeAuditoria
{
    public const string Id = "reporteria-generar-paquetes-de-auditoria";
    public const string Proceso = "GeneracionDePaquetesDeAuditoria";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoGenerarPaquetesDeAuditoria> _logger;

    public TrabajoGenerarPaquetesDeAuditoria(IServiceScopeFactory alcances, ILogger<TrabajoGenerarPaquetesDeAuditoria> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    public async Task<int> Ejecutar(CancellationToken ct = default)
    {
        IReadOnlyList<Guid> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
            pendientes = await alcance.ServiceProvider.GetRequiredService<IExportacionesRepository>().PendientesAsync(20, ct);

        foreach (var id in pendientes)
            await Generar(id, ct);
        await PurgarVencidos(ct);
        return pendientes.Count;
    }

    private async Task Generar(Guid id, CancellationToken ct)
    {
        Result<PaqueteArmado> armado;
        try
        {
            armado = await EnAlcance(s => s.Send(new ArmarPaqueteDeAuditoria(id), ct));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "No se pudo armar el paquete de auditoría {Exportacion}.", id);
            armado = new Error("Exportacion.ErrorAlGenerar", "Ocurrió un error al armar el paquete; puede regenerarlo.");
        }

        var resultado = armado.EsExito
            ? await EnAlcance(s => s.Send(new CompletarExportacionParaAuditoria(id, armado.Valor), ct))
            : armado.Error == ExportacionErrors.YaTerminada ? Result.Exito()
            : await EnAlcance(s => s.Send(new FallarExportacionParaAuditoria(id, armado.Error.Descripcion), ct));
        if (resultado.EsFallo)
        {
            _logger.LogWarning("La exportación {Exportacion} no se pudo cerrar: {Error}", id, resultado.Error);
            if (armado.EsExito)
                await EnAlcance(s => s.Send(new FallarExportacionParaAuditoria(id, resultado.Error.Descripcion), ct));
        }
    }

    private async Task<T> EnAlcance<T>(Func<ISender, Task<T>> accion)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(proceso: Proceso);
        return await accion(alcance.ServiceProvider.GetRequiredService<ISender>());
    }

    /// <summary>
    /// Borra los objetos remotos de los paquetes cuyo enlace venció hace más de un día. Una falla se registra como
    /// advertencia y no detiene el resto; el proceso es idempotente y se reintenta en la siguiente pasada.
    /// </summary>
    private async Task PurgarVencidos(CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        var db = servicios.GetRequiredService<ReporteriaDbContext>();
        var limite = servicios.GetRequiredService<IReloj>().Ahora.AddDays(-1);
        var vencidas = await db.Exportaciones.AsNoTracking()
            .Where(e => e.Estado == EstadoDeExportacion.Generada && e.VenceEn != null && e.VenceEn < limite)
            .Select(e => e.Id).ToListAsync(ct);
        var almacen = servicios.GetRequiredService<IAlmacenDePaquetes>();
        foreach (var id in vencidas)
        {
            var eliminado = await almacen.EliminarAsync(id, ct);
            if (eliminado.EsFallo)
                _logger.LogWarning("No se pudo eliminar el paquete vencido de la exportación {Exportacion}: {Error}", id, eliminado.Error);
        }
    }
}
