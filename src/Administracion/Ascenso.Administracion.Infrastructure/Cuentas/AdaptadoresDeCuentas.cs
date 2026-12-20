using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Administracion.Application.Cuentas;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Infrastructure.Contexto;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Administracion.Infrastructure.Cuentas;

internal sealed class CuentasRepository : ICuentasRepository
{
    private readonly AdministracionDbContext _db;

    public CuentasRepository(AdministracionDbContext db) => _db = db;

    public Task<Cuenta?> ObtenerAsync(UsuarioId id, CancellationToken ct = default) => _db.Cuentas.SingleOrDefaultAsync(c => c.Id == id, ct);

    public void Agregar(Cuenta cuenta) => _db.Cuentas.Add(cuenta);
}

/// <summary>Evento de Keycloak ya traducido (para no repetirlo).</summary>
public sealed class EventoDeIdentidadProcesado
{
    public string Clave { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public DateTimeOffset Instante { get; set; }
}

internal sealed class RegistroDeEventosDeIdentidad : IRegistroDeEventosDeIdentidad
{
    private readonly AdministracionDbContext _db;

    public RegistroDeEventosDeIdentidad(AdministracionDbContext db) => _db = db;

    public async Task<DateTimeOffset?> UltimoInstanteAsync(CancellationToken ct = default) =>
        await _db.EventosDeIdentidadProcesados.MaxAsync(e => (DateTimeOffset?)e.Instante, ct);

    public async Task<IReadOnlySet<string>> ProcesadosDesdeAsync(DateTimeOffset desde, CancellationToken ct = default) =>
        (await _db.EventosDeIdentidadProcesados.Where(e => e.Instante >= desde).Select(e => e.Clave).ToListAsync(ct)).ToHashSet();

    public void MarcarProcesado(EventoDeIdentidad evento) =>
        _db.EventosDeIdentidadProcesados.Add(new EventoDeIdentidadProcesado
        {
            Clave = evento.Clave, Tipo = evento.Tipo, Instante = evento.Instante.ToUniversalTime()
        });
}

/// <summary>
/// Eventos de usuario de Keycloak (<c>GET /admin/realms/{realm}/events</c>, rol <c>view-events</c> de la cuenta de servicio).
/// La API filtra por día y devuelve primero los más recientes: se pagina hasta pasar el instante pedido.
/// </summary>
internal sealed class FuenteDeEventosDeKeycloak : IFuenteDeEventosDeIdentidad
{
    private const int Pagina = 200;
    private static readonly string[] Tipos =
    {
        EventosDeKeycloak.Inicio, EventosDeKeycloak.ErrorDeInicio, EventosDeKeycloak.CorreoVerificado, EventosDeKeycloak.AccionRequerida,
        EventosDeKeycloak.ContrasenaActualizada,
        EventosDeKeycloak.CredencialActualizada, EventosDeKeycloak.SegundoFactorActualizado, EventosDeKeycloak.BloqueoTemporal
    };

    private readonly ClienteDeAdministracionKeycloak _keycloak;
    private readonly ILogger<FuenteDeEventosDeKeycloak> _logger;

    public FuenteDeEventosDeKeycloak(ClienteDeAdministracionKeycloak keycloak, ILogger<FuenteDeEventosDeKeycloak> logger)
    {
        _keycloak = keycloak;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<EventoDeIdentidad>>> LeerDesdeAsync(DateTimeOffset desde, CancellationToken ct = default)
    {
        try
        {
            var dia = desde.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var tipos = string.Join("&", Tipos.Select(t => "type=" + t));
            var eventos = new List<EventoDeIdentidad>();
            for (var primero = 0; ; primero += Pagina)
            {
                var pagina = await _keycloak.LeerAsync<List<EventoKc>>($"/events?dateFrom={dia}&{tipos}&first={primero}&max={Pagina}", ct) ?? new();
                eventos.AddRange(pagina.Where(e => e.UserId is not null).Select(Traducir).Where(e => e.Instante >= desde));
                if (pagina.Count < Pagina || DateTimeOffset.FromUnixTimeMilliseconds(pagina[^1].Time) < desde) break;
            }
            return eventos.OrderBy(e => e.Instante).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Keycloak: no se pudieron leer los eventos de usuario.");
            return Result.Fallo<IReadOnlyList<EventoDeIdentidad>>(Application.Usuarios.ErroresDeIdentidad.ProveedorNoDisponible);
        }
    }

    private static EventoDeIdentidad Traducir(EventoKc e) =>
        new($"{e.Time}|{e.Type}|{e.UserId}|{e.Error}", e.Type, new UsuarioId(Guid.Parse(e.UserId!)),
            DateTimeOffset.FromUnixTimeMilliseconds(e.Time), e.Error, e.Details ?? new Dictionary<string, string>());

    private sealed record EventoKc(long Time, string Type, string? UserId, string? Error, Dictionary<string, string>? Details);
}

/// <summary>Sin cuenta de servicio de Keycloak no hay eventos que traducir.</summary>
internal sealed class FuenteDeEventosNoDisponible : IFuenteDeEventosDeIdentidad
{
    public Task<Result<IReadOnlyList<EventoDeIdentidad>>> LeerDesdeAsync(DateTimeOffset desde, CancellationToken ct = default) =>
        Task.FromResult(Result.Exito<IReadOnlyList<EventoDeIdentidad>>(Array.Empty<EventoDeIdentidad>()));
}

/// <summary>Solo Development y pruebas: los eventos se agregan a mano.</summary>
public sealed class FuenteDeEventosSimulada : IFuenteDeEventosDeIdentidad
{
    private readonly ConcurrentQueue<EventoDeIdentidad> _eventos = new();

    public void Agregar(string tipo, Guid usuarioId, DateTimeOffset instante, string? error = null, IReadOnlyDictionary<string, string>? detalles = null) =>
        _eventos.Enqueue(new EventoDeIdentidad($"{instante.ToUnixTimeMilliseconds()}|{tipo}|{usuarioId}|{Guid.NewGuid()}", tipo,
            new UsuarioId(usuarioId), instante, error, detalles ?? new Dictionary<string, string>()));

    public Task<Result<IReadOnlyList<EventoDeIdentidad>>> LeerDesdeAsync(DateTimeOffset desde, CancellationToken ct = default) =>
        Task.FromResult(Result.Exito<IReadOnlyList<EventoDeIdentidad>>(_eventos.Where(e => e.Instante >= desde).OrderBy(e => e.Instante).ToList()));
}

/// <summary>
/// Acceso a la API de administración de Keycloak con la cuenta de servicio <c>KEYCLOAK_ADMIN_CLIENTE_ID</c> /
/// <c>KEYCLOAK_ADMIN_CLIENTE_SECRETO</c> (client credentials). Guarda el token hasta poco antes de que venza.
/// </summary>
public sealed class ClienteDeAdministracionKeycloak
{
    private readonly HttpClient _http;
    private readonly string _base;
    private readonly string _realm;
    private readonly string _clienteId;
    private readonly string _secreto;
    private readonly SemaphoreSlim _candado = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenVenceEn;

    public ClienteDeAdministracionKeycloak(HttpClient http, IConfiguration configuracion)
    {
        _http = http;
        _base = (configuracion["KEYCLOAK_URL"] ?? string.Empty).TrimEnd('/');
        _realm = configuracion["KEYCLOAK_REALM"] ?? "ascenso";
        _clienteId = configuracion["KEYCLOAK_ADMIN_CLIENTE_ID"] ?? string.Empty;
        _secreto = configuracion["KEYCLOAK_ADMIN_CLIENTE_SECRETO"] ?? string.Empty;
    }

    public async Task<T?> LeerAsync<T>(string ruta, CancellationToken ct)
    {
        using var respuesta = await EnviarAsync(HttpMethod.Get, ruta, null, ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound) return default;
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(ct);
    }

    public async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo, CancellationToken ct)
    {
        var solicitud = new HttpRequestMessage(metodo, $"{_base}/admin/realms/{_realm}{ruta}");
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
        if (cuerpo is not null) solicitud.Content = JsonContent.Create(cuerpo);
        return await _http.SendAsync(solicitud, ct);
    }

    private async Task<string> TokenAsync(CancellationToken ct)
    {
        await _candado.WaitAsync(ct);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenVenceEn) return _token;
            using var respuesta = await _http.PostAsync($"{_base}/realms/{_realm}/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials", ["client_id"] = _clienteId, ["client_secret"] = _secreto
                }), ct);
            respuesta.EnsureSuccessStatusCode();
            var token = await respuesta.Content.ReadFromJsonAsync<TokenKc>(ct) ?? throw new HttpRequestException("Keycloak no devolvió un token.");
            _token = token.AccessToken;
            _tokenVenceEn = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, token.ExpiresIn - 30));
            return _token;
        }
        finally
        {
            _candado.Release();
        }
    }

    private sealed record TokenKc(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}

/// <summary>Cada minuto traduce los eventos nuevos de Keycloak a la bitácora (HU-73, HU-74).</summary>
public sealed class TrabajoTraducirEventosDeIdentidad
{
    public const string Id = "administracion-traducir-eventos-de-identidad";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoTraducirEventosDeIdentidad> _logger;

    public TrabajoTraducirEventosDeIdentidad(IServiceScopeFactory alcances, ILogger<TrabajoTraducirEventosDeIdentidad> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public async Task<int> Ejecutar(CancellationToken ct = default)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new TraducirEventosDeIdentidad(), ct);
        if (resultado.EsFallo)
        {
            _logger.LogWarning("No se pudieron traducir los eventos de Keycloak: {Error}", resultado.Error);
            return 0;
        }
        return resultado.Valor;
    }
}

/// <summary>
/// La cuenta del postulante recibe el rol Becario cuando Programas habilita al becario (<c>BecarioHabilitado</c>,
/// <c>{ becarioId, usuarioId }</c>) o cuando la aceptación de la oferta trae la cuenta (<c>usuarioId</c>, <c>cuentaId</c>
/// o <c>actor</c>). CA-73.5.
/// </summary>
internal sealed class ManejadorDeRolDeBecario : IManejadorDeEventoRecibido
{
    private static readonly string[] CamposDeLaCuenta = { "usuarioId", "cuentaId", "actor" };

    private readonly ISender _sender;

    public ManejadorDeRolDeBecario(ISender sender, string tipo)
    {
        _sender = sender;
        Tipo = tipo;
    }

    public string Tipo { get; }

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        if (CamposDeLaCuenta.Select(c => Id(evento.Contenido, c)).FirstOrDefault(id => id is not null) is not { } cuenta)
            return Result.Exito(); // sin la cuenta no hay a quién asignar el rol
        var becarioId = Id(evento.Contenido, "becarioId");
        return await _sender.Send(new AsignarRolDeBecario(cuenta, becarioId), ct);
    }

    private static Guid? Id(JsonElement contenido, string nombre)
    {
        if (contenido.ValueKind != JsonValueKind.Object || !contenido.TryGetProperty(nombre, out var valor)) return null;
        if (valor.ValueKind == JsonValueKind.Object && (valor.TryGetProperty("valor", out var x) || valor.TryGetProperty("value", out x))) valor = x;
        return valor.ValueKind == JsonValueKind.String && Guid.TryParse(valor.GetString(), out var id) && id != Guid.Empty ? id : null;
    }
}

/// <summary>
/// Propaga el atributo <c>identificacion</c> a Keycloak cuando Postulaciones registra o actualiza el perfil
/// (<c>PerfilDePostulanteRegistrado</c> / <c>PerfilDePostulanteActualizado</c>, sobre común o legado en PascalCase).
/// Lee los campos sin distinguir mayúsculas y compone <c>{tipoIdentificacion}-{numeroIdentificacion}</c> si no viene
/// <c>identificacion</c>. Los eventos históricos sin el dato se aceptan sin bloquear la bandeja. RD-25: no registra el
/// valor en bitácora ni en eventos.
/// </summary>
internal sealed class ManejadorDeIdentificacionDeCuenta : IManejadorDeEventoRecibido
{
    private static readonly string[] CamposDeLaCuenta = { "cuentaId", "usuarioId", "actor" };

    private readonly ISender _sender;

    public ManejadorDeIdentificacionDeCuenta(ISender sender, string tipo)
    {
        _sender = sender;
        Tipo = tipo;
    }

    public string Tipo { get; }

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        if (CamposDeLaCuenta.Select(c => Id(evento.Contenido, c)).FirstOrDefault(id => id is not null) is not { } cuenta)
            return Result.Exito(); // sin la cuenta no hay a quién propagar el atributo
        if (Identificacion(evento.Contenido) is not { } identificacion)
            return Result.Exito(); // evento histórico sin el dato: no bloquea la bandeja
        return await _sender.Send(new PropagarIdentificacionDeCuenta(cuenta, identificacion), ct);
    }

    private static string? Identificacion(JsonElement contenido)
    {
        if (Texto(contenido, "identificacion") is { Length: > 0 } identificacion) return identificacion;
        var tipo = Texto(contenido, "tipoIdentificacion");
        var numero = Texto(contenido, "numeroIdentificacion");
        return tipo is { Length: > 0 } && numero is { Length: > 0 } ? $"{tipo}-{numero}" : null;
    }

    private static Guid? Id(JsonElement contenido, string nombre) =>
        Texto(contenido, nombre) is { } texto && Guid.TryParse(texto, out var id) && id != Guid.Empty ? id : null;

    /// <summary>Lee una propiedad sin distinguir mayúsculas y soporta envoltorios <c>{ valor }</c> / <c>{ value }</c>.</summary>
    private static string? Texto(JsonElement contenido, string nombre)
    {
        if (!TryGet(contenido, nombre, out var valor)) return null;
        if (valor.ValueKind == JsonValueKind.Object &&
            (TryGet(valor, "valor", out var envoltorio) || TryGet(valor, "value", out envoltorio)))
            valor = envoltorio;
        var texto = valor.ValueKind switch
        {
            JsonValueKind.String => valor.GetString(),
            JsonValueKind.Number => valor.GetRawText(),
            _ => null
        };
        return texto?.Trim();
    }

    private static bool TryGet(JsonElement contenido, string nombre, out JsonElement valor)
    {
        if (contenido.ValueKind == JsonValueKind.Object)
            foreach (var propiedad in contenido.EnumerateObject())
                if (string.Equals(propiedad.Name, nombre, StringComparison.OrdinalIgnoreCase))
                {
                    valor = propiedad.Value;
                    return true;
                }
        valor = default;
        return false;
    }
}
