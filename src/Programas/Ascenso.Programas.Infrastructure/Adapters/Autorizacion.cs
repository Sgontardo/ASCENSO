using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>Perfil base D-A7-08 para la autorización simulada de Development/Testing y la transición.</summary>
internal static class PerfilDeAutorizacionBase
{
    private static readonly IReadOnlySet<string> PermisosDireccion = new HashSet<string>(StringComparer.Ordinal)
    {
        PermisosDeProgramas.RegistrarProgramas,
        PermisosDeProgramas.AprobarProgramas,
        PermisosDeProgramas.RegistrarDonantesYAportes,
        PermisosDeProgramas.RegistrarConvenios,
        PermisosDeProgramas.VerConsolidadoInstitucional,
        PermisosDeProgramas.ConsultarBitacora
    };

    private static readonly IReadOnlySet<string> PermisosCoordinador = new HashSet<string>(StringComparer.Ordinal)
    {
        PermisosDeProgramas.ConfigurarProgramas,
        PermisosDeProgramas.EmitirOfertas,
        PermisosDeProgramas.RevisarCompromisos,
        PermisosDeProgramas.ConsultarBitacora
    };

    // CA-29.6 (HU-29): el AdministradorFinanciero registra donantes y aportes; se conserva su compatibilidad
    // mientras el catálogo D-A7-08 se aplica al personal interno por permiso.
    private static readonly IReadOnlySet<string> PermisosAdministradorFinanciero = new HashSet<string>(StringComparer.Ordinal)
    {
        PermisosDeProgramas.RegistrarDonantesYAportes
    };

    public static ContextoDeAutorizacion Desde(Guid usuarioId, string? rol)
    {
        var normalizado = (rol ?? string.Empty).Trim();
        return normalizado switch
        {
            TiposDeUsuario.Direccion => new ContextoDeAutorizacion(usuarioId, true, TiposDeUsuario.Direccion,
                PermisosDireccion, "Todos", new HashSet<Guid>()),
            TiposDeUsuario.Coordinador => new ContextoDeAutorizacion(usuarioId, true, TiposDeUsuario.Coordinador,
                PermisosCoordinador, "Programas", new HashSet<Guid>()),
            TiposDeUsuario.AdministradorFinanciero => new ContextoDeAutorizacion(usuarioId, true,
                TiposDeUsuario.AdministradorFinanciero, PermisosAdministradorFinanciero, "Todos", new HashSet<Guid>()),
            TiposDeUsuario.PersonalInterno => new ContextoDeAutorizacion(usuarioId, true,
                TiposDeUsuario.PersonalInterno, new HashSet<string>(), "Programas", new HashSet<Guid>()),
            _ => new ContextoDeAutorizacion(usuarioId, false, normalizado.Length == 0 ? "Desconocido" : normalizado,
                new HashSet<string>(), "Programas", new HashSet<Guid>())
        };
    }
}

/// <summary>
/// Adaptador HTTP del servicio de autorización del Área 7 (HU-76/HU-77):
/// <c>GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{usuarioId}</c>. Se registra scoped: memoiza dentro
/// de la misma solicitud HTTP para no duplicar la llamada entre behaviors, pero NO cachea entre solicitudes (I-T4).
/// Cualquier error de red, timeout, 4xx/5xx o JSON inválido devuelve null (fail-closed 503).
/// </summary>
public sealed class AutorizacionHttp : IAutorizacion
{
    public const string NombreCliente = "AutorizacionArea7";
    public const string ClaveUrl = "AREA7_AUTORIZACION_URL";
    public const string PrefijoCredenciales = "PROGRAMAS_ADMINISTRACION";

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<AutorizacionHttp>? _logger;
    private readonly Dictionary<Guid, Task<ContextoDeAutorizacion?>> _consultas = new();

    public AutorizacionHttp(HttpClient http, IConfiguration configuracion, ILogger<AutorizacionHttp>? logger = null)
    {
        _http = http;
        _configuracion = configuracion;
        _logger = logger;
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
            var urlBase = _configuracion[ClaveUrl]?.Trim();
            Uri? destino;
            if (!string.IsNullOrWhiteSpace(urlBase))
            {
                if (!Uri.TryCreate(urlBase.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri)
                    || baseUri.Scheme is not ("http" or "https") || baseUri.UserInfo.Length != 0)
                    return null;
                destino = new Uri(baseUri, $"internos/autorizacion/contexto/{usuarioId}");
            }
            else if (_http.BaseAddress is { } baseAddress)
            {
                destino = new Uri(baseAddress, $"internos/autorizacion/contexto/{usuarioId}");
            }
            else
            {
                return null;
            }

            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(5));
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, destino);
            var prefijo = PrefijoCredenciales;
            if (!string.IsNullOrWhiteSpace(_configuracion[$"{prefijo}_CLIENT_ID"])
                && !string.IsNullOrWhiteSpace(_configuracion[$"{prefijo}_CLIENT_SECRET"]))
            {
                solicitud.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(
                    _http, _configuracion, prefijo, limite.Token);
            }

            using var respuesta = await _http.SendAsync(solicitud, limite.Token);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return new ContextoDeAutorizacion(usuarioId, false, "Desconocido", new HashSet<string>(),
                    "Programas", new HashSet<Guid>());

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
                (remoto.Permisos ?? []).ToHashSet(StringComparer.Ordinal),
                remoto.Alcance ?? "Programas",
                (remoto.Programas ?? []).Where(p => p != Guid.Empty).ToHashSet());
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && ex is HttpRequestException or OperationCanceledException or JsonException
                or NotSupportedException or InvalidOperationException)
        {
            _logger?.LogError(ex, "No se pudo consultar el acceso de {Usuario} en el servicio de autorización.", usuarioId);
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
/// Desactivar, Restablecer); sin override deriva el perfil base D-A7-08 del rol del JWT.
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
            (programas ?? []).Where(p => p != Guid.Empty).ToHashSet());
    }

    public void Configurar(Guid usuarioId, IEnumerable<string> permisos, bool todos, params Guid[] programas) =>
        Configurar(usuarioId, permisos, todos ? "Todos" : "Programas", programas);

    public void Revocar(Guid usuarioId, string permiso)
    {
        var actual = ContextoActual(usuarioId);
        _contextos[usuarioId] = actual with
        {
            Permisos = actual.Permisos.Where(p => !string.Equals(p, permiso, StringComparison.Ordinal))
                .ToHashSet(StringComparer.Ordinal)
        };
    }

    public void Desactivar(Guid usuarioId)
    {
        var actual = ContextoActual(usuarioId);
        _contextos[usuarioId] = actual with { Activo = false };
    }

    public void Restablecer(Guid usuarioId) => _contextos.TryRemove(usuarioId, out _);

    public Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default)
    {
        if (_contextos.TryGetValue(usuarioId, out var configurado))
            return Task.FromResult<ContextoDeAutorizacion?>(configurado);

        var usuario = UsuarioActual();
        if (usuario is null)
            return Task.FromResult<ContextoDeAutorizacion?>(new ContextoDeAutorizacion(
                usuarioId, false, "Desconocido", new HashSet<string>(), "Programas", new HashSet<Guid>()));

        return Task.FromResult<ContextoDeAutorizacion?>(PerfilDeAutorizacionBase.Desde(usuarioId, usuario.Rol));
    }

    private ContextoDeAutorizacion ContextoActual(Guid usuarioId)
    {
        if (_contextos.TryGetValue(usuarioId, out var configurado))
            return configurado;

        var usuario = UsuarioActual();
        return usuario is null
            ? new ContextoDeAutorizacion(usuarioId, true, "PersonalInterno", new HashSet<string>(),
                "Programas", new HashSet<Guid>())
            : PerfilDeAutorizacionBase.Desde(usuarioId, usuario.Rol);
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
