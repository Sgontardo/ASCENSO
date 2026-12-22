using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Calendario;
using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Ascenso.Administracion.Infrastructure.Calendario;

internal sealed class CalendarioAcademicoRepository : ICalendarioAcademicoRepository
{
    private readonly AdministracionDbContext _db;

    public CalendarioAcademicoRepository(AdministracionDbContext db) => _db = db;

    public async Task<CalendarioAcademico> ObtenerAsync(CancellationToken ct = default)
    {
        var calendario = await _db.Calendarios.SingleOrDefaultAsync(c => c.Id == CalendarioAcademico.IdUnico, ct);
        if (calendario is not null)
            return calendario;

        // Primera vez: si dos solicitudes lo crean a la vez, la clave primaria deja pasar solo una (409 a la otra).
        calendario = CalendarioAcademico.Nuevo();
        _db.Calendarios.Add(calendario);
        return calendario;
    }
}

internal sealed class LecturaDelCalendario : ILecturaDelCalendario
{
    private readonly AdministracionDbContext _db;

    public LecturaDelCalendario(AdministracionDbContext db) => _db = db;

    private IQueryable<PeriodoAcademico> Periodos =>
        _db.Calendarios.AsNoTracking().SelectMany(c => c.Periodos);

    public async Task<IReadOnlyList<PeriodoDto>> ListarAsync(DateOnly? desde, DateOnly? hasta, CancellationToken ct = default)
    {
        var consulta = Periodos;
        if (desde is { } d) consulta = consulta.Where(p => p.Rango.Fin >= d);
        if (hasta is { } h) consulta = consulta.Where(p => p.Rango.Inicio <= h);
        var periodos = await consulta.OrderBy(p => p.Rango.Inicio).ToListAsync(ct);
        return periodos.Select(PeriodoDto.Desde).ToList();
    }

    public async Task<PeriodoDto?> ActualAsync(CancellationToken ct = default) =>
        await Periodos.Where(p => p.Estado == EstadoDePeriodo.Actual).FirstOrDefaultAsync(ct) is { } p ? PeriodoDto.Desde(p) : null;

    public async Task<PeriodoDto?> PorIdAsync(PeriodoId id, CancellationToken ct = default) =>
        await Periodos.Where(p => p.Id == id).FirstOrDefaultAsync(ct) is { } p ? PeriodoDto.Desde(p) : null;

    public async Task<PeriodoDto?> PorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var valor = CodigoDePeriodo.Crear(codigo);
        if (valor.EsFallo) return null;
        return await Periodos.Where(p => p.Codigo == valor.Valor).FirstOrDefaultAsync(ct) is { } p ? PeriodoDto.Desde(p) : null;
    }
}

/// <summary>
/// Fecha de hoy en la zona horaria de la Fundación (<c>Calendario:ZonaHoraria</c>, por defecto America/Caracas).
/// </summary>
public sealed class FechaDeLaFundacion : IFechaDeLaFundacion
{
    public const string ClaveZonaHoraria = "Calendario:ZonaHoraria";
    public const string ZonaPorDefecto = "America/Caracas";

    private readonly IReloj _reloj;
    private readonly TimeZoneInfo _zona;

    public FechaDeLaFundacion(IReloj reloj, IConfiguration configuracion)
    {
        _reloj = reloj;
        _zona = ZonaDesde(configuracion);
    }

    public DateOnly Hoy => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_reloj.Ahora, _zona).DateTime);

    public static TimeZoneInfo ZonaDesde(IConfiguration configuracion) =>
        TimeZoneInfo.FindSystemTimeZoneById(configuracion[ClaveZonaHoraria] is { Length: > 0 } zona ? zona : ZonaPorDefecto);
}

/// <summary>
/// Solo Development: ningún periodo está en uso. Las Áreas 1, 3 y 5 todavía no exponen la consulta de uso.
/// </summary>
internal sealed class ConsultaDeUsoDePeriodoSimulada : IConsultaDeUsoDePeriodo
{
    public const string ClaveUsar = "UsoDePeriodo:UsarSimulado";

    public Task<bool?> EstaLigadoAsync(CodigoDePeriodo codigo, CancellationToken ct = default) =>
        Task.FromResult<bool?>(false);
}

/// <summary>
/// Fuera de desarrollo, enquanto las áreas no expongan la consulta de uso, no se puede verificar y por lo tanto no
/// se elimina ningún periodo (fallo cerrado, CA-78.6). Contrato pendiente de acordar con las Áreas 1, 3 y 5.
/// </summary>
internal sealed class ConsultaDeUsoDePeriodoNoDisponible : IConsultaDeUsoDePeriodo
{
    public Task<bool?> EstaLigadoAsync(CodigoDePeriodo codigo, CancellationToken ct = default) =>
        Task.FromResult<bool?>(null);
}

/// <summary>
/// Consulta HTTP real de uso de periodo contra las Áreas 1, 3 y 5 (<c>GET /internos/periodos/{codigo}/en-uso</c>)
/// usando el JWT M2M de <c>administracion-calendario</c>. Política fail-closed: solo permite eliminar cuando las
/// tres áreas confirman <c>{ enUso: false }</c>; cualquier error o respuesta inválida devuelve null (CA-78.6).
/// </summary>
internal sealed class ConsultaDeUsoDePeriodoHttp : IConsultaDeUsoDePeriodo
{
    public const string NombreCliente = "AdministracionCalendario";
    public const string ClaveClienteId = "ADMINISTRACION_CALENDARIO_CLIENT_ID";
    public const string ClaveClienteSecreto = "ADMINISTRACION_CALENDARIO_CLIENT_SECRET";

    public static readonly string[] ClavesUrls =
    {
        "AREA1_POSTULACIONES_URL", "AREA3_PROGRAMAS_URL", "AREA5_GESTION_BECAS_URL"
    };

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<ConsultaDeUsoDePeriodoHttp> _logger;

    public ConsultaDeUsoDePeriodoHttp(HttpClient http, IConfiguration configuracion,
        ILogger<ConsultaDeUsoDePeriodoHttp> logger)
    {
        _http = http;
        _configuracion = configuracion;
        _logger = logger;
    }

    public static bool TieneUrlsValidas(IConfiguration configuracion) =>
        ClavesUrls.All(clave => UrlValida(configuracion[clave]) is not null);

    public async Task<bool?> EstaLigadoAsync(CodigoDePeriodo codigo, CancellationToken ct = default)
    {
        var urls = ClavesUrls.Select(clave => UrlValida(_configuracion[clave])).ToArray();
        if (urls.Any(url => url is null))
        {
            _logger.LogError("Falta configurar las URLs de las Áreas 1, 3 y 5 para consultar el uso del periodo {Codigo}.", codigo.Valor);
            return null;
        }

        var ruta = $"internos/periodos/{Uri.EscapeDataString(codigo.Valor)}/en-uso";
        foreach (var url in urls)
        {
            try
            {
                using var respuesta = await _http.GetAsync($"{url!.TrimEnd('/')}/{ruta}", ct);
                if (respuesta.StatusCode != HttpStatusCode.OK)
                {
                    _logger.LogError("El área {Url} respondió {Estado} al consultar el uso del periodo {Codigo}.",
                        url, (int)respuesta.StatusCode, codigo.Valor);
                    return null;
                }

                var cuerpo = await respuesta.Content.ReadFromJsonAsync<UsoDePeriodoRespuesta>(cancellationToken: ct);
                if (cuerpo?.EnUso is not { } enUso)
                {
                    _logger.LogError("El área {Url} devolvió una respuesta inválida al consultar el uso del periodo {Codigo}.",
                        url, codigo.Valor);
                    return null;
                }
                if (enUso) return true;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested &&
                ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException or IOException)
            {
                _logger.LogError(ex, "No se pudo consultar el uso del periodo {Codigo} en el área {Url}.", codigo.Valor, url);
                return null;
            }
        }
        return false;
    }

    private static string? UrlValida(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || uri.UserInfo.Length != 0)
            return null;
        return uri.AbsoluteUri;
    }

    private sealed record UsoDePeriodoRespuesta(bool? EnUso);
}
