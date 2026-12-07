using System.Globalization;
using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Institucional;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Institucional;
using Ascenso.Reporteria.Infrastructure.Bitacora;
using Ascenso.Reporteria.Infrastructure.Contexto;
using Ascenso.Reporteria.Infrastructure.Impacto;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Reporteria.Infrastructure.Institucional;

/// <summary>Estado actual de cada postulación (Área 1, Evaluación y Programas), sin datos del postulante.</summary>
public sealed class PostulacionProyectada
{
    public Guid PostulacionId { get; set; }
    public Guid ProgramaId { get; set; }

    /// <summary>Ciclo de postulación (cicloId de Postulaciones): agrupa los postulantes activos del panel (HU-80).</summary>
    public Guid? CicloId { get; set; }
    public Guid? UniversidadId { get; set; }
    public Guid? CarreraId { get; set; }
    public string Estado { get; set; } = string.Empty;

    /// <summary>Cuándo se recibió (o se vio por primera vez): ubica la postulación en su periodo.</summary>
    public DateTimeOffset Fecha { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}

public sealed class ArchivoInstitucionalGuardado
{
    public Guid ExportacionId { get; set; }
    public byte[] Contenido { get; set; } = Array.Empty<byte>();
}

/// <summary>
/// Proyección de postulaciones por estado para el consolidado (HU-69 §4.1 del DDD). Toma el último estado por fecha:
/// un evento que llega tarde no pisa uno más reciente. El nombre del programa viene en <c>PostulacionRecibida</c>.
/// </summary>
internal sealed class ProyeccionesInstitucionales : IManejadorDeEventoRecibido
{
    private static readonly Dictionary<string, string> Estados = new(StringComparer.Ordinal)
    {
        ["PostulacionRecibida"] = "Recibida",
        ["PostulacionEnVerificacion"] = "EnVerificacion",
        ["PostulacionEnEvaluacion"] = "EnEvaluacion",
        ["PostulacionNoElegible"] = "NoElegible",
        ["PostulacionOtorgada"] = "Otorgada",
        ["OfertaEmitida"] = "Otorgada",
        ["PostulacionRechazada"] = "Rechazada",
        ["PostulacionRechazadaPorDobleBeneficio"] = "Rechazada",
        ["PostulacionRetirada"] = "Retirada"
    };

    private readonly ReporteriaDbContext _db;

    public ProyeccionesInstitucionales(ReporteriaDbContext db) => _db = db;

    public bool Atiende(string tipo) => Estados.ContainsKey(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var c = evento.Contenido;
        if (Id(c, "postulacionId") is not { } id)
            return new Error("Validacion.EventoIncompleto", $"Al evento {evento.Tipo} le falta postulacionId.");
        var cuando = (evento.OcurridoEn ?? evento.RecibidoEn).ToUniversalTime();
        var fila = await _db.Set<PostulacionProyectada>().FindAsync(new object[] { id }, ct);
        if (fila is null)
        {
            if (Id(c, "programaId") is not { } programa)
                return new Error("Validacion.EventoIncompleto", $"Al evento {evento.Tipo} le falta programaId.");
            _db.Add(fila = new PostulacionProyectada { PostulacionId = id, ProgramaId = programa, Fecha = cuando, ActualizadoEn = DateTimeOffset.MinValue });
        }

        fila.CicloId = Id(c, "cicloId") ?? fila.CicloId;
        if (evento.Tipo == "PostulacionRecibida")
        {
            fila.UniversidadId = Id(c, "universidadId") ?? fila.UniversidadId;
            fila.CarreraId = Id(c, "carreraId") ?? fila.CarreraId;
            fila.Fecha = (Fecha(c, "recibidaEn") ?? cuando).ToUniversalTime();
            if (Texto(c, "nombrePrograma") is { } nombre)
                await Nombre("Programa", fila.ProgramaId, nombre, ct);
        }
        if (cuando >= fila.ActualizadoEn)
        {
            fila.Estado = Estados[evento.Tipo];
            fila.ActualizadoEn = cuando;
        }
        await _db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    private async Task Nombre(string tipo, Guid id, string nombre, CancellationToken ct)
    {
        var fila = await _db.Set<NombreProyectado>().FindAsync(new object[] { tipo, id }, ct);
        if (fila is null) _db.Add(fila = new NombreProyectado { Tipo = tipo, Id = id });
        fila.Nombre = nombre[..Math.Min(nombre.Length, 200)];
    }

    private static Guid? Id(JsonElement c, string nombre)
    {
        if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty(nombre, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Object && (v.TryGetProperty("valor", out var x) || v.TryGetProperty("value", out x))) v = x;
        return v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var id) && id != Guid.Empty ? id : null;
    }

    private static string? Texto(JsonElement c, string nombre) =>
        c.ValueKind == JsonValueKind.Object && c.TryGetProperty(nombre, out var v) && v.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString()!.Trim() : null;

    private static DateTimeOffset? Fecha(JsonElement c, string nombre) =>
        Texto(c, nombre) is { } t && DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var f) ? f : null;
}

/// <summary>Lee los hechos del consolidado de las proyecciones; las fechas pasan a días de la Fundación (UTC-4).</summary>
internal sealed class ConsultaInstitucionalEnBase : IConsultaInstitucional
{
    private static readonly TimeSpan DesfaseDeLaFundacion = TimeSpan.FromHours(-4);

    private readonly ReporteriaDbContext _db;

    public ConsultaInstitucionalEnBase(ReporteriaDbContext db) => _db = db;

    public async Task<HechosInstitucionales> HechosAsync(Guid? programaId, CancellationToken ct = default)
    {
        var postulaciones = await _db.Set<PostulacionProyectada>().AsNoTracking()
            .Where(p => programaId == null || p.ProgramaId == programaId)
            .Select(p => new { p.ProgramaId, p.UniversidadId, p.CarreraId, p.Estado, p.Fecha }).ToListAsync(ct);

        var becas = await (
                from b in _db.Becas.AsNoTracking()
                where programaId == null || b.ProgramaId == programaId
                join o in _db.Set<OfertaProyectada>().AsNoTracking() on b.OfertaId equals o.OfertaId into ofertas
                from o in ofertas.DefaultIfEmpty()
                select new
                {
                    b.BecaId, b.ProgramaId, UniversidadId = o == null ? (Guid?)null : o.UniversidadId,
                    CarreraId = o == null ? (Guid?)null : o.CarreraId, b.Estado, b.OtorgadaEn, b.FinalizadaEl
                })
            .ToListAsync(ct);

        var aportes = await _db.Aportes.AsNoTracking()
            .Where(a => programaId == null || a.ProgramaId == programaId)
            .Select(a => new { a.ProgramaId, a.Monto, a.RegistradoEn, a.PeriodoAcademicoId }).ToListAsync(ct);

        var porBeca = becas.ToDictionary(b => b.BecaId);
        var ids = porBeca.Keys.ToList();
        var desembolsos = await _db.Desembolsos.AsNoTracking().Where(d => ids.Contains(d.BecaId))
            .Select(d => new { d.BecaId, d.Monto, d.PagadoEn, d.MontoDevuelto, d.DevueltoEn }).ToListAsync(ct);

        var hechosDeDesembolso = new List<HechoDeDesembolso>();
        foreach (var d in desembolsos)
        {
            var beca = porBeca[d.BecaId];
            if (d.PagadoEn is { } pagado)
                hechosDeDesembolso.Add(new HechoDeDesembolso(beca.ProgramaId, beca.UniversidadId, beca.CarreraId, d.Monto, Dia(pagado)));
            if (d.DevueltoEn is { } devuelto && d.MontoDevuelto > 0)
                hechosDeDesembolso.Add(new HechoDeDesembolso(beca.ProgramaId, beca.UniversidadId, beca.CarreraId, -d.MontoDevuelto, Dia(devuelto)));
        }

        return new HechosInstitucionales(
            postulaciones.Select(p => new HechoDePostulacion(p.ProgramaId, p.UniversidadId, p.CarreraId, p.Estado, Dia(p.Fecha))).ToList(),
            becas.Select(b => new HechoDeBeca(b.ProgramaId, b.UniversidadId, b.CarreraId, b.Estado, Dia(b.OtorgadaEn), b.FinalizadaEl)).ToList(),
            aportes.Select(a => new HechoDeAporte(a.ProgramaId, a.Monto, Dia(a.RegistradoEn), a.PeriodoAcademicoId)).ToList(),
            hechosDeDesembolso);
    }

    public Task<DateTimeOffset?> ActualizadoEnAsync(CancellationToken ct = default) =>
        _db.EventosRecibidos.AsNoTracking().Where(e => e.ProcesadoEn != null).MaxAsync(e => e.ProcesadoEn, ct);

    public async Task<IReadOnlyDictionary<string, string>> NombresAsync(IEnumerable<string> claves, CancellationToken ct = default)
    {
        var ids = claves.Select(c => Guid.TryParse(c, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<string, string>();
        var nombres = await _db.Set<NombreProyectado>().AsNoTracking().Where(n => ids.Contains(n.Id)).ToListAsync(ct);
        return nombres.GroupBy(n => n.Id).ToDictionary(g => g.Key.ToString(), g => g.First().Nombre);
    }

    private static DateOnly Dia(DateTimeOffset fecha) => DateOnly.FromDateTime(fecha.ToOffset(DesfaseDeLaFundacion).DateTime);
}

internal sealed class ExportacionesDeReporteRepository : IExportacionesDeReporteRepository
{
    private readonly ReporteriaDbContext _db;

    public ExportacionesDeReporteRepository(ReporteriaDbContext db) => _db = db;

    public void Agregar(ExportacionDeReporte exportacion) => _db.ExportacionesDeReporte.Add(exportacion);

    public Task<ExportacionDeReporte?> ObtenerAsync(Guid id, CancellationToken ct = default) =>
        _db.ExportacionesDeReporte.SingleOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(int maximo, CancellationToken ct = default) =>
        await _db.ExportacionesDeReporte.AsNoTracking()
            .Where(e => e.Estado == EstadoDeExportacionDeReporte.EnProceso && e.EnSegundoPlano)
            .OrderBy(e => e.SolicitadaEn).Take(maximo).Select(e => e.Id).ToListAsync(ct);
}

internal sealed class ArchivosInstitucionalesEnBase : IArchivosInstitucionales
{
    private readonly ReporteriaDbContext _db;

    public ArchivosInstitucionalesEnBase(ReporteriaDbContext db) => _db = db;

    public void Guardar(Guid exportacionId, byte[] contenido) =>
        _db.Add(new ArchivoInstitucionalGuardado { ExportacionId = exportacionId, Contenido = contenido });

    public async Task<byte[]?> LeerAsync(Guid exportacionId, CancellationToken ct = default) =>
        (await _db.Set<ArchivoInstitucionalGuardado>().AsNoTracking().SingleOrDefaultAsync(a => a.ExportacionId == exportacionId, ct))?.Contenido;
}

/// <summary>CSV (";" y protección contra fórmulas) o PDF de texto, con los mismos totales que la vista.</summary>
internal sealed class GeneradorDeArchivoInstitucional : IGeneradorDeArchivoInstitucional
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    public byte[] Generar(ConsolidadoDto c, FormatoDeReporte formato)
    {
        var estados = c.Totales.PostulacionesPorEstado.Keys
            .Concat(c.Filas.SelectMany(f => f.Totales.PostulacionesPorEstado.Keys)).Distinct().OrderBy(e => e, StringComparer.Ordinal).ToList();
        var filas = c.Filas.Select(f => (f.Nombre, f.Totales)).Append((Nombre: "Total", Totales: c.Totales)).ToList();

        if (formato == FormatoDeReporte.Csv)
            return ArchivoCsv.Crear(
                new[] { "Grupo" }.Concat(estados.Select(e => $"Postulaciones {e}"))
                    .Concat(new[] { "Postulaciones", "Becarios activos", "Presupuesto gestionado", "Presupuesto desembolsado" }),
                filas.Select(f => new[] { f.Nombre }.Concat(estados.Select(e => f.Totales.PostulacionesPorEstado.GetValueOrDefault(e).ToString(Invariante)))
                    .Concat(new[]
                    {
                        f.Totales.Postulaciones.ToString(Invariante), f.Totales.BecariosActivos.ToString(Invariante),
                        f.Totales.PresupuestoGestionado?.ToString("0.00", Invariante), f.Totales.PresupuestoDesembolsado.ToString("0.00", Invariante)
                    })));

        var lineas = new List<string>
        {
            "FUNDACIÓN ASCENSO · CONSOLIDADO INSTITUCIONAL",
            $"Periodo: {c.Filtros.Periodo}{(c.Desde is { } d ? $" ({d:dd/MM/yyyy} al {c.Hasta:dd/MM/yyyy})" : string.Empty)}    Agrupado por: {c.Filtros.Agrupar}",
            $"Programa: {c.Filtros.ProgramaId?.ToString() ?? "todos"}    Universidad: {c.Filtros.UniversidadId?.ToString() ?? "todas"}    Carrera: {c.Filtros.CarreraId?.ToString() ?? "todas"}",
            $"Datos actualizados al {(c.ActualizadoEn is { } a ? a.ToOffset(TimeSpan.FromHours(-4)).ToString("dd/MM/yyyy HH:mm", Invariante) : "sin datos")} (hora de Venezuela)",
            string.Empty
        };
        foreach (var (nombre, t) in filas)
        {
            lineas.Add(nombre.ToUpperInvariant());
            lineas.Add($"  Postulaciones: {t.Postulaciones} ({string.Join(", ", t.PostulacionesPorEstado.Select(e => $"{e.Key} {e.Value}"))})");
            lineas.Add($"  Becarios activos: {t.BecariosActivos}    Gestionado: {t.PresupuestoGestionado?.ToString("N2", Invariante) ?? "no aplica"}    Desembolsado: {t.PresupuestoDesembolsado.ToString("N2", Invariante)}");
        }
        if (c.Aviso is { } aviso) lineas.AddRange(new[] { string.Empty, aviso });
        return PdfDeTexto.Crear(lineas);
    }
}

/// <summary>Cada minuto genera las exportaciones grandes pendientes (FA-1) como el sistema.</summary>
public sealed class TrabajoExportacionesInstitucionales
{
    public const string Id = "reporteria-exportaciones-institucionales";
    public const string Proceso = "ExportacionesDelConsolidadoInstitucional";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoExportacionesInstitucionales> _logger;

    public TrabajoExportacionesInstitucionales(IServiceScopeFactory alcances, ILogger<TrabajoExportacionesInstitucionales> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    public async Task<int> Ejecutar(CancellationToken ct = default)
    {
        IReadOnlyList<Guid> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
            pendientes = await alcance.ServiceProvider.GetRequiredService<IExportacionesDeReporteRepository>().PendientesAsync(10, ct);

        foreach (var id in pendientes)
        {
            Result resultado;
            try
            {
                resultado = await EnAlcance(s => s.Send(new GenerarExportacionDeReporte(id), ct));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudo generar la exportación del consolidado {Exportacion}.", id);
                resultado = new Error("Institucional.ErrorAlGenerar", "Ocurrió un error al generar el archivo; vuelva a exportar.");
            }
            if (resultado.EsFallo)
                await EnAlcance(s => s.Send(new FallarExportacionDeReporte(id, resultado.Error.Descripcion), ct));
        }
        return pendientes.Count;
    }

    private async Task<T> EnAlcance<T>(Func<ISender, Task<T>> accion)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(proceso: Proceso);
        return await accion(alcance.ServiceProvider.GetRequiredService<ISender>());
    }
}
