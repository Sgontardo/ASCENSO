using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Application.Impacto;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Impacto;
using Ascenso.Reporteria.Infrastructure.Bitacora;
using Ascenso.Reporteria.Infrastructure.Contexto;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Reporteria.Infrastructure.Impacto;

internal sealed class ReportesDeImpactoRepository : IReportesDeImpactoRepository
{
    private readonly ReporteriaDbContext _db;

    public ReportesDeImpactoRepository(ReporteriaDbContext db) => _db = db;

    public void Agregar(ReporteDeImpacto reporte) => _db.ReportesDeImpacto.Add(reporte);

    public Task<ReporteDeImpacto?> ObtenerAsync(Guid id, CancellationToken ct = default) =>
        _db.ReportesDeImpacto.SingleOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<ReporteDeImpacto>> ListarAsync(Guid? donanteId, int maximo, CancellationToken ct = default) =>
        await _db.ReportesDeImpacto.AsNoTracking()
            .Where(r => donanteId == null || r.DonanteId == donanteId)
            .OrderByDescending(r => r.FechaDeCorte).Take(maximo).ToListAsync(ct);
}

internal sealed class ProgramacionesDeImpactoRepository : IProgramacionesDeImpactoRepository
{
    private readonly ReporteriaDbContext _db;

    public ProgramacionesDeImpactoRepository(ReporteriaDbContext db) => _db = db;

    public void Agregar(ProgramacionDeReporteDeImpacto programacion) => _db.ProgramacionesDeImpacto.Add(programacion);

    public Task<ProgramacionDeReporteDeImpacto?> ObtenerAsync(Guid id, CancellationToken ct = default) =>
        _db.ProgramacionesDeImpacto.SingleOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<ProgramacionDeReporteDeImpacto>> ActivasAsync(Guid? donanteId, CancellationToken ct = default) =>
        await _db.ProgramacionesDeImpacto
            .Where(p => p.Activa && (donanteId == null || p.DonanteId == donanteId))
            .OrderBy(p => p.CreadaEn).ToListAsync(ct);
}

/// <summary>
/// Arma los datos del reporte solo con proyecciones (RN-23). Un aporte es del periodo si referencia su id en el
/// calendario o si se registró entre sus fechas; una beca cuenta si estuvo vigente en algún momento del periodo.
/// </summary>
internal sealed class DatosDeImpactoEnBase : IDatosDeImpacto
{
    private static readonly TimeSpan DesfaseDeLaFundacion = TimeSpan.FromHours(-4);
    private const string SinDato = "Sin dato";

    private readonly ReporteriaDbContext _db;

    public DatosDeImpactoEnBase(ReporteriaDbContext db) => _db = db;

    public async Task<IReadOnlyList<Guid>> ProgramasDelDonanteAsync(Guid donanteId, CancellationToken ct = default) =>
        await _db.Aportes.AsNoTracking().Where(a => a.DonanteId == donanteId).Select(a => a.ProgramaId).Distinct().ToListAsync(ct);

    public async Task<DatosDeImpacto> LeerAsync(Guid donanteId, IReadOnlyList<Guid> programas, RangoDelPeriodo periodo,
        CancellationToken ct = default)
    {
        var desde = Inicio(periodo.Inicio);
        var hasta = Inicio(periodo.Fin.AddDays(1));
        var aportes = await _db.Aportes.AsNoTracking()
            .Where(a => a.DonanteId == donanteId
                        && ((periodo.Id != null && a.PeriodoAcademicoId == periodo.Id) || (a.RegistradoEn >= desde && a.RegistradoEn < hasta)))
            .Select(a => new { a.ProgramaId, a.Monto })
            .ToListAsync(ct);
        var elegidos = programas.Count > 0 ? programas : aportes.Select(a => a.ProgramaId).Distinct().ToList();

        var resultado = new List<ProgramaParaElReporte>();
        foreach (var programa in elegidos)
        {
            var becas = await Becas(programa, periodo, desde, hasta, ct);
            var todasLasBecas = _db.Becas.Where(b => b.ProgramaId == programa).Select(b => b.BecaId);
            var pagado = await _db.Desembolsos.AsNoTracking()
                .Where(d => todasLasBecas.Contains(d.BecaId) && d.PagadoEn >= desde && d.PagadoEn < hasta).SumAsync(d => (decimal?)d.Monto, ct) ?? 0;
            var devuelto = await _db.Desembolsos.AsNoTracking()
                .Where(d => todasLasBecas.Contains(d.BecaId) && d.DevueltoEn >= desde && d.DevueltoEn < hasta)
                .SumAsync(d => (decimal?)d.MontoDevuelto, ct) ?? 0;
            var comprometido = (await _db.Presupuestos.AsNoTracking().SingleOrDefaultAsync(p => p.ProgramaId == programa, ct))?.Comprometido ?? 0;
            resultado.Add(new ProgramaParaElReporte(programa, aportes.Where(a => a.ProgramaId == programa).Sum(a => a.Monto), comprometido,
                pagado - devuelto, becas));
        }

        var nombre = (await _db.Donantes.AsNoTracking().SingleOrDefaultAsync(d => d.DonanteId == donanteId, ct))?.Nombre;
        return new DatosDeImpacto(nombre, resultado);
    }

    private async Task<IReadOnlyList<BecaParaElReporte>> Becas(Guid programa, RangoDelPeriodo periodo, DateTimeOffset desde,
        DateTimeOffset hasta, CancellationToken ct)
    {
        var filas = await (
                from b in _db.Becas.AsNoTracking()
                where b.ProgramaId == programa && b.OtorgadaEn < hasta && (b.FinalizadaEl == null || b.FinalizadaEl >= periodo.Inicio)
                join o in _db.Set<OfertaProyectada>().AsNoTracking() on b.OfertaId equals o.OfertaId into ofertas
                from o in ofertas.DefaultIfEmpty()
                join u in _db.Set<NombreProyectado>().AsNoTracking().Where(n => n.Tipo == NombreProyectado.Universidad)
                    on o.UniversidadId equals u.Id into universidades
                from u in universidades.DefaultIfEmpty()
                join c in _db.Set<NombreProyectado>().AsNoTracking().Where(n => n.Tipo == NombreProyectado.Carrera)
                    on o.CarreraId equals c.Id into carreras
                from c in carreras.DefaultIfEmpty()
                join p in _db.Becarios.AsNoTracking() on b.BecarioId equals p.BecarioId into becarios
                from p in becarios.DefaultIfEmpty()
                select new
                {
                    b.BecaId, b.Estado, b.FinalizadaEl, b.RenovadaEn, Universidad = u == null ? null : u.Nombre,
                    Carrera = c == null ? null : c.Nombre, Nombre = p == null ? null : p.Nombre
                })
            .ToListAsync(ct);

        var ids = filas.Select(f => f.BecaId).ToList();
        var promedios = await _db.Set<PromedioProyectado>().AsNoTracking()
            .Where(p => ids.Contains(p.BecaId) && (p.Periodo == periodo.Codigo || (p.Periodo == "" && p.RegistradoEn >= desde && p.RegistradoEn < hasta)))
            .ToListAsync(ct);

        return filas.Select(f =>
        {
            var promedio = promedios.Where(p => p.BecaId == f.BecaId)
                .OrderByDescending(p => p.Periodo == periodo.Codigo).ThenByDescending(p => p.RegistradoEn).FirstOrDefault();
            var finalizoEnElPeriodo = f.FinalizadaEl is { } fin && fin >= periodo.Inicio && fin <= periodo.Fin;
            return new BecaParaElReporte(f.BecaId, f.Nombre, f.Universidad ?? SinDato, f.Carrera ?? SinDato, promedio?.Promedio,
                f.RenovadaEn >= desde && f.RenovadaEn < hasta, finalizoEnElPeriodo && f.Estado == "Concluida",
                finalizoEnElPeriodo && f.Estado == "Revocada", f.FinalizadaEl);
        }).ToList();
    }

    private static DateTimeOffset Inicio(DateOnly dia) =>
        new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), DesfaseDeLaFundacion).ToUniversalTime();
}

internal sealed class ArchivosDeImpactoEnBase : IArchivosDeImpacto
{
    private readonly ReporteriaDbContext _db;

    public ArchivosDeImpactoEnBase(ReporteriaDbContext db) => _db = db;

    public void Guardar(Guid reporteId, byte[] pdf) => _db.Add(new PdfDeReporte { ReporteId = reporteId, Contenido = pdf });

    public async Task<byte[]?> LeerAsync(Guid reporteId, CancellationToken ct = default) =>
        (await _db.Set<PdfDeReporte>().AsNoTracking().SingleOrDefaultAsync(p => p.ReporteId == reporteId, ct))?.Contenido
        ?? _db.ChangeTracker.Entries<PdfDeReporte>().FirstOrDefault(e => e.Entity.ReporteId == reporteId)?.Entity.Contenido;

    public string CrearEnlace(Guid reporteId, DateTimeOffset venceEn)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        _db.Add(new EnlaceDeReporte { HashDelToken = Hash(token), ReporteId = reporteId, VenceEn = venceEn });
        return token;
    }

    public async Task<Guid?> ReporteDelEnlaceAsync(string token, DateTimeOffset ahora, CancellationToken ct = default)
    {
        var hash = Hash(token);
        return (await _db.Set<EnlaceDeReporte>().AsNoTracking().SingleOrDefaultAsync(e => e.HashDelToken == hash && e.VenceEn > ahora, ct))
            ?.ReporteId;
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary><c>ReporteDeImpacto:Umbral</c> (5), <c>ReporteDeImpacto:DiasDeVigenciaDelEnlace</c> (30) y <c>REPORTERIA_URL_PUBLICA</c>.</summary>
internal sealed class PoliticaDeImpactoDesdeConfiguracion : IPoliticaDeImpacto
{
    public PoliticaDeImpactoDesdeConfiguracion(IConfiguration configuracion)
    {
        Umbral = configuracion.GetValue<int?>("ReporteDeImpacto:Umbral") is { } umbral && umbral > 0
            ? umbral : PoliticaDeAnonimizacion.UmbralPorDefecto;
        VigenciaDelEnlace = TimeSpan.FromDays(configuracion.GetValue<int?>("ReporteDeImpacto:DiasDeVigenciaDelEnlace") is { } dias && dias > 0
            ? dias : 30);
        UrlPublica = configuracion["REPORTERIA_URL_PUBLICA"] is { Length: > 0 } url ? url : "http://localhost:5008";
    }

    public int Umbral { get; }
    public TimeSpan VigenciaDelEnlace { get; }
    public string UrlPublica { get; }
}

/// <summary>PDF de texto, sin librerías externas (como el de la bitácora). El diseño con logotipo queda pendiente.</summary>
internal sealed class GeneradorDePdfDeImpacto : IGeneradorDePdfDeImpacto
{
    private static readonly CultureInfo Venezuela = CultureInfo.GetCultureInfo("es-VE");

    public byte[] Generar(ReporteDeImpacto r)
    {
        var c = r.Contenido;
        var lineas = new List<string>
        {
            "FUNDACIÓN ASCENSO · REPORTE DE IMPACTO",
            $"Donante: {r.NombreDelDonante ?? r.DonanteId.ToString()}",
            $"Periodo académico: {r.Periodo} ({r.Desde:dd/MM/yyyy} al {r.Hasta:dd/MM/yyyy})",
            $"Datos al {r.FechaDeCorte.ToOffset(TimeSpan.FromHours(-4)):dd/MM/yyyy HH:mm} (hora de Venezuela)",
            string.Empty,
            $"Becarios: {c.Becarios}    Aporte del donante en el periodo: {Monto(c.AporteTotal)}",
            string.Empty
        };
        foreach (var p in c.Programas)
        {
            lineas.Add($"PROGRAMA {p.ProgramaId}");
            lineas.Add($"  Becarios: {p.Becarios}    Promedio académico: {(p.PromedioAgregado is { } prom ? prom.ToString("0.00", Venezuela) : "sin datos suficientes")}");
            lineas.Add($"  Aporte del donante: {Monto(p.AporteDelDonante)}    Comprometido: {Monto(p.Comprometido)}    Desembolsado: {Monto(p.Desembolsado)}");
            lineas.Add($"  Renovación: {p.TasaDeRenovacion:0.#}%    Conclusión: {p.TasaDeConclusion:0.#}%    Revocación: {p.TasaDeRevocacion:0.#}%");
            lineas.Add("  Por universidad: " + string.Join(", ", p.PorUniversidad.Select(g => $"{g.Nombre} ({g.Becarios})")));
            lineas.Add("  Por carrera: " + string.Join(", ", p.PorCarrera.Select(g => $"{g.Nombre} ({g.Becarios})")));
            lineas.Add(string.Empty);
        }
        lineas.Add("PERFILES INDIVIDUALES");
        if (c.Perfiles.Count == 0)
            lineas.Add("  " + ContenidoDelReporte.SinPerfiles);
        foreach (var perfil in c.Perfiles)
        {
            var datos = new[]
            {
                perfil.Nombre, perfil.Universidad, perfil.Carrera,
                perfil.Promedio is { } pr ? $"promedio {pr.ToString("0.00", Venezuela)}" : null
            }.Where(d => d is not null);
            lineas.Add("  - " + (string.Join(" · ", datos) is { Length: > 0 } texto ? texto : "Becario del programa"));
            if (perfil.Testimonio is { } testimonio) lineas.Add($"    \"{testimonio}\"");
        }
        lineas.Add(string.Empty);
        lineas.Add($"Los grupos con menos de {c.Umbral} becarios se muestran en \"Otras\". Este reporte no contiene datos socioeconómicos");
        lineas.Add("ni de identificación de los becarios; los perfiles solo incluyen lo que cada becario autorizó.");
        return PdfDeTexto.Crear(lineas);
    }

    private static string Monto(decimal monto) => monto.ToString("N2", Venezuela);
}

/// <summary>
/// Contacto del donante en Programas (<c>GET {AREA3_PROGRAMAS_URL}/api/programas/donantes/{id}</c>), con la misma
/// sesión de la Dirección que pidió el envío. Sin respuesta, 503: no se envía a ciegas.
/// </summary>
internal sealed class ContactoDeDonantesHttp : IContactoDeDonantes
{
    public const string ClaveUrl = "AREA3_PROGRAMAS_URL";

    private readonly HttpClient _http;
    private readonly ContextoDeEjecucion _contexto;
    private readonly ILogger<ContactoDeDonantesHttp> _logger;

    public ContactoDeDonantesHttp(HttpClient http, ContextoDeEjecucion contexto, ILogger<ContactoDeDonantesHttp> logger)
    {
        _http = http;
        _contexto = contexto;
        _logger = logger;
    }

    public async Task<Result<ContactoDelDonante>> ObtenerAsync(Guid donanteId, CancellationToken ct = default)
    {
        try
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, $"api/programas/donantes/{donanteId}");
            if (_contexto.AutorizacionDeLaSolicitud is { } cabecera && AuthenticationHeaderValue.TryParse(cabecera, out var valor))
                solicitud.Headers.Authorization = valor;
            using var respuesta = await _http.SendAsync(solicitud, ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound) return new ContactoDelDonante(null, null);
            respuesta.EnsureSuccessStatusCode();
            var donante = await respuesta.Content.ReadFromJsonAsync<DonanteRemoto>(cancellationToken: ct);
            return new ContactoDelDonante(donante?.Nombre, donante?.Contacto?.Correo);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                   && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo consultar el contacto del donante {Donante} en Programas.", donanteId);
            return DonantesErrors.NoDisponible;
        }
    }

    private sealed record DonanteRemoto(string? Nombre, ContactoRemoto? Contacto);

    private sealed record ContactoRemoto(string? Correo);
}

/// <summary>Solo Development y pruebas: contactos registrados con <see cref="Registrar"/>; los demás, sin correo.</summary>
public sealed class ContactoDeDonantesSimulado : IContactoDeDonantes
{
    public const string ClaveUsar = "Donantes:UsarSimulado";

    private readonly ConcurrentDictionary<Guid, ContactoDelDonante> _contactos = new();

    public void Registrar(Guid donante, string? nombre, string? correo) => _contactos[donante] = new ContactoDelDonante(nombre, correo);

    public Task<Result<ContactoDelDonante>> ObtenerAsync(Guid donanteId, CancellationToken ct = default) =>
        Task.FromResult(Result.Exito(_contactos.GetValueOrDefault(donanteId) ?? new ContactoDelDonante(null, null)));
}

internal sealed class ContactoDeDonantesNoDisponible : IContactoDeDonantes
{
    public Task<Result<ContactoDelDonante>> ObtenerAsync(Guid donanteId, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<ContactoDelDonante>(DonantesErrors.NoDisponible));
}

public static class DonantesErrors
{
    public static readonly Error NoDisponible = new("Integracion.DonantesNoDisponible",
        "No se pudo consultar el contacto del donante en Programas; inténtelo más tarde.");
}

/// <summary>
/// Cada minuto genera los reportes programados pendientes (FA-5), como el sistema. Un reporte que falla se reintenta
/// hasta 5 veces y luego queda como fallido en <c>ejecucion_programada</c>.
/// </summary>
public sealed class TrabajoReportesDeImpactoProgramados
{
    public const string Id = "reporteria-reportes-de-impacto-programados";
    public const string Proceso = "ReportesDeImpactoProgramados";
    private const int MaximoDeIntentos = 5;

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoReportesDeImpactoProgramados> _logger;

    public TrabajoReportesDeImpactoProgramados(IServiceScopeFactory alcances, ILogger<TrabajoReportesDeImpactoProgramados> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    public async Task<int> Ejecutar(CancellationToken ct = default)
    {
        List<(Guid Programacion, string Periodo)> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
            pendientes = (await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Set<EjecucionProgramada>().AsNoTracking()
                    .Where(e => e.Estado == EjecucionProgramada.Pendiente).OrderBy(e => e.CreadaEn).Take(20)
                    .Select(e => new { e.ProgramacionId, e.Periodo }).ToListAsync(ct))
                .Select(e => (e.ProgramacionId, e.Periodo)).ToList();

        foreach (var (programacion, periodo) in pendientes)
        {
            Result resultado;
            try
            {
                await using var alcance = _alcances.CreateAsyncScope();
                alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(proceso: Proceso);
                resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new GenerarReporteProgramado(programacion, periodo), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudo generar el reporte programado {Programacion} de {Periodo}.", programacion, periodo);
                resultado = new Error("Impacto.ErrorAlGenerar", ex.Message);
            }
            await Registrar(programacion, periodo, resultado, ct);
        }
        return pendientes.Count;
    }

    private async Task Registrar(Guid programacion, string periodo, Result resultado, CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>();
        var fila = await db.Set<EjecucionProgramada>().SingleAsync(e => e.ProgramacionId == programacion && e.Periodo == periodo, ct);
        fila.Intentos++;
        if (resultado.EsExito || fila.Intentos >= MaximoDeIntentos)
        {
            fila.Estado = resultado.EsExito ? EjecucionProgramada.Hecha : EjecucionProgramada.Fallida;
            fila.TerminadaEn = alcance.ServiceProvider.GetRequiredService<IReloj>().Ahora;
        }
        fila.Error = resultado.EsFallo ? resultado.Error.ToString()[..Math.Min(resultado.Error.ToString().Length, 500)] : null;
        await db.SaveChangesAsync(ct);
    }
}
