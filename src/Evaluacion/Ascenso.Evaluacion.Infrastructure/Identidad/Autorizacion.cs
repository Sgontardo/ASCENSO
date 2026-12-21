using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.Evaluacion.Infrastructure.Identidad;

/// <summary>
/// Perfil base D-A7-08 para los modos simulados y la transición de personal sin alta en Development.
/// </summary>
internal static class PerfilDeAutorizacionBase
{
    private static readonly IReadOnlySet<string> PermisosCoordinador = new HashSet<string>(StringComparer.Ordinal)
    {
        PermisosDeEvaluacion.ConformarComite,
        PermisosDeEvaluacion.ConfigurarRubrica,
        PermisosDeEvaluacion.AsignarEvaluadores,
        PermisosDeEvaluacion.CerrarRevision,
        PermisosDeEvaluacion.EmitirRanking,
        PermisosDeEvaluacion.ResolverCasosLimite,
        PermisosDeEvaluacion.VerDatosSocioeconomicos
    };

    private static readonly IReadOnlySet<string> PermisosEvaluador = new HashSet<string>(StringComparer.Ordinal)
    {
        PermisosDeEvaluacion.EvaluarPostulaciones,
        PermisosDeEvaluacion.VerDatosSocioeconomicos
    };

    public static ContextoDeAutorizacion Desde(Guid usuarioId, string? rol, IEnumerable<Guid> programasACargo)
    {
        var programas = programasACargo.Where(p => p != Guid.Empty).ToHashSet();
        return rol switch
        {
            "Coordinador" => new ContextoDeAutorizacion(
                usuarioId, true, "Coordinador", PermisosCoordinador, "Programas", programas),
            "MiembroDelComite" => new ContextoDeAutorizacion(
                usuarioId, true, "MiembroDelComite", PermisosEvaluador, "Todos", new HashSet<Guid>()),
            "AdministradorFinanciero" => new ContextoDeAutorizacion(
                usuarioId, true, "AdministradorFinanciero", new HashSet<string>(), "Todos", new HashSet<Guid>()),
            "PersonalInterno" => new ContextoDeAutorizacion(
                usuarioId, true, "PersonalInterno", new HashSet<string>(), "Programas", programas),
            _ => new ContextoDeAutorizacion(
                usuarioId, false, rol ?? "Desconocido", new HashSet<string>(), "Programas",
                new HashSet<Guid>())
        };
    }
}

/// <summary>
/// Adaptador HTTP del servicio de autorización del Área 7 (HU-76/HU-77):
/// <c>GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{usuarioId}</c>. Se registra scoped y solo
/// memoiza dentro de la misma solicitud HTTP (para no duplicar la llamada entre behaviors), sin caché entre
/// solicitudes (I-T4). Cualquier error de red, timeout, 4xx/5xx o JSON inválido devuelve null (fail-closed 503).
/// </summary>
public sealed class AutorizacionHttp : IAutorizacion
{
    public const string NombreCliente = "AutorizacionArea7";
    public const string ClaveUrl = "AREA7_AUTORIZACION_URL";
    public const string ClavePermitirPersonalSinAlta = "Autorizacion:PermitirPersonalSinAlta";

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;
    private readonly IHostEnvironment? _entorno;
    private readonly IUsuarioActual? _usuario;
    private readonly ILogger<AutorizacionHttp>? _logger;
    private readonly Dictionary<Guid, Task<ContextoDeAutorizacion?>> _consultas = new();
    private readonly bool _permitirPersonalSinAlta;

    public AutorizacionHttp(
        HttpClient http,
        IConfiguration configuracion,
        IHostEnvironment? entorno = null,
        IUsuarioActual? usuario = null,
        ILogger<AutorizacionHttp>? logger = null)
    {
        _http = http;
        _configuracion = configuracion;
        _entorno = entorno;
        _usuario = usuario;
        _logger = logger;
        _permitirPersonalSinAlta = configuracion.GetValue<bool>(ClavePermitirPersonalSinAlta)
            && (entorno?.IsDevelopment()
                ?? string.Equals(configuracion["ASPNETCORE_ENVIRONMENT"], "Development",
                    StringComparison.OrdinalIgnoreCase));
    }

    public Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default)
    {
        lock (_consultas)
        {
            if (_consultas.TryGetValue(usuarioId, out var existente))
                return existente;

            var consulta = ConsultarAsync(usuarioId, ct);
            _consultas[usuarioId] = consulta;
            return consulta;
        }
    }

    private async Task<ContextoDeAutorizacion?> ConsultarAsync(Guid usuarioId, CancellationToken ct)
    {
        try
        {
            var baseUrl = _configuracion[ClaveUrl]?.Trim();
            Uri? baseUri = !string.IsNullOrWhiteSpace(baseUrl)
                ? new Uri(baseUrl.TrimEnd('/') + "/", UriKind.Absolute)
                : _http.BaseAddress;
            if (baseUri is null)
                return null;

            var destino = new Uri(baseUri, $"internos/autorizacion/contexto/{usuarioId}");
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(5));
            using var respuesta = await _http.GetAsync(destino, limite.Token);

            if (respuesta.StatusCode == HttpStatusCode.NotFound)
            {
                if (_permitirPersonalSinAlta)
                    return PerfilDeAutorizacionBase.Desde(
                        usuarioId, _usuario?.Rol, _usuario?.ProgramasACargo.Select(p => p.Valor) ?? []);
                return new ContextoDeAutorizacion(
                    usuarioId, false, "Desconocido", new HashSet<string>(), "Programas", new HashSet<Guid>());
            }

            if (!respuesta.IsSuccessStatusCode)
            {
                _logger?.LogError("El servicio de autorización respondió {Estado} para {Usuario}.",
                    respuesta.StatusCode, usuarioId);
                return null;
            }

            var remoto = await respuesta.Content.ReadFromJsonAsync<ContextoRemoto>(cancellationToken: limite.Token);
            if (remoto is null)
            {
                _logger?.LogError("El servicio de autorización no devolvió contexto para {Usuario}.", usuarioId);
                return null;
            }

            return new ContextoDeAutorizacion(
                usuarioId,
                remoto.Activo,
                remoto.Tipo ?? string.Empty,
                (remoto.Permisos ?? new List<string>()).ToHashSet(StringComparer.Ordinal),
                remoto.Alcance ?? "Programas",
                (remoto.Programas ?? new List<Guid>()).Where(p => p != Guid.Empty).ToHashSet());
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                or NotSupportedException or InvalidOperationException)
        {
            _logger?.LogError(ex, "No se pudo consultar el acceso de {Usuario} en el servicio de autorización.",
                usuarioId);
            return null;
        }
    }

    private sealed record ContextoRemoto(
        bool Activo,
        string? Tipo,
        List<string>? Permisos,
        string? Alcance,
        List<Guid>? Programas);
}

/// <summary>
/// Autorización simulada para Development y pruebas. Permite overrides por usuarioId (Configurar, Revocar,
/// Desactivar, Restablecer); sin override deriva el perfil base D-A7-08 del rol y los programas del JWT.
/// </summary>
public sealed class AutorizacionSimulada : IAutorizacion
{
    public const string ClaveUsar = "Autorizacion:UsarSimulado";

    private readonly IHttpContextAccessor? _accesor;
    private readonly ConcurrentDictionary<Guid, ContextoDeAutorizacion> _contextos = new();

    public AutorizacionSimulada() { }

    public AutorizacionSimulada(IHttpContextAccessor accesor) => _accesor = accesor;

    public void Configurar(Guid usuarioId, ContextoDeAutorizacion contexto) =>
        _contextos[usuarioId] = contexto;

    public void Configurar(
        Guid usuarioId,
        IEnumerable<string> permisos,
        string alcance = "Todos",
        IEnumerable<Guid>? programas = null,
        bool activo = true,
        string tipo = "PersonalInterno")
    {
        _contextos[usuarioId] = new ContextoDeAutorizacion(
            usuarioId,
            activo,
            tipo,
            permisos.ToHashSet(StringComparer.Ordinal),
            alcance,
            (programas ?? Array.Empty<Guid>()).ToHashSet());
    }

    public void Configurar(Guid usuarioId, IEnumerable<string> permisos, bool todos, params Guid[] programas) =>
        Configurar(usuarioId, permisos, todos ? "Todos" : "Programas", programas);

    public void Configurar(UsuarioId usuarioId, ContextoDeAutorizacion contexto) =>
        Configurar(usuarioId.Valor, contexto);

    public void Configurar(
        UsuarioId usuarioId,
        IEnumerable<string> permisos,
        string alcance = "Todos",
        IEnumerable<Guid>? programas = null,
        bool activo = true,
        string tipo = "PersonalInterno") =>
        Configurar(usuarioId.Valor, permisos, alcance, programas, activo, tipo);

    public void Revocar(Guid usuarioId, string permiso)
    {
        var actual = ContextoActual(usuarioId);
        _contextos[usuarioId] = actual with
        {
            Permisos = actual.Permisos.Where(p => !string.Equals(p, permiso, StringComparison.Ordinal))
                .ToHashSet(StringComparer.Ordinal)
        };
    }

    public void Revocar(UsuarioId usuarioId, string permiso) => Revocar(usuarioId.Valor, permiso);

    public void Desactivar(Guid usuarioId)
    {
        var actual = ContextoActual(usuarioId);
        _contextos[usuarioId] = actual with { Activo = false };
    }

    public void Desactivar(UsuarioId usuarioId) => Desactivar(usuarioId.Valor);

    public void Restablecer(Guid usuarioId) => _contextos.TryRemove(usuarioId, out _);

    public void Restablecer(UsuarioId usuarioId) => Restablecer(usuarioId.Valor);

    public Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default)
    {
        if (_contextos.TryGetValue(usuarioId, out var configurado))
            return Task.FromResult<ContextoDeAutorizacion?>(configurado);

        var usuario = UsuarioActual();
        if (usuario is null)
            return Task.FromResult<ContextoDeAutorizacion?>(new ContextoDeAutorizacion(
                usuarioId, false, "Desconocido", new HashSet<string>(), "Programas", new HashSet<Guid>()));

        return Task.FromResult<ContextoDeAutorizacion?>(PerfilDeAutorizacionBase.Desde(
            usuarioId, usuario.Rol, usuario.ProgramasACargo.Select(p => p.Valor)));
    }

    private ContextoDeAutorizacion ContextoActual(Guid usuarioId)
    {
        if (_contextos.TryGetValue(usuarioId, out var configurado))
            return configurado;

        var usuario = UsuarioActual();
        return usuario is null
            ? new ContextoDeAutorizacion(usuarioId, true, "PersonalInterno", new HashSet<string>(), "Programas",
                new HashSet<Guid>())
            : PerfilDeAutorizacionBase.Desde(usuarioId, usuario.Rol, usuario.ProgramasACargo.Select(p => p.Valor));
    }

    private IUsuarioActual? UsuarioActual() =>
        _accesor?.HttpContext?.RequestServices.GetService(typeof(IUsuarioActual)) as IUsuarioActual;
}

/// <summary>Sin servicio de autorización configurado no se puede saber el acceso: 503 fail-closed.</summary>
public sealed class AutorizacionNoDisponible : IAutorizacion
{
    public Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default) =>
        Task.FromResult<ContextoDeAutorizacion?>(null);
}
