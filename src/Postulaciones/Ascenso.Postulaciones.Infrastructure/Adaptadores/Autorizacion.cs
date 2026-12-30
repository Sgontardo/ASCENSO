using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

/// <summary>
/// Servicio de autorización del Área 7 (HU-77):
/// <c>GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{usuarioId}?roles=...</c>.
/// Se consulta en cada operación, sin caché local (I-T4); si no responde o responde inválido, 503 fail-closed.
/// El JWT M2M es opcional durante la transición previa al Change 15: si faltan las credenciales de servicio,
/// la llamada se hace sin token para no bloquear el flujo mientras la ruta siga siendo anónima.
/// </summary>
public sealed class AutorizacionHttp : IAutorizacion
{
    public const string ClaveUrl = "AREA7_AUTORIZACION_URL";

    private readonly HttpClient _http;
    private readonly ILogger<AutorizacionHttp>? _logger;

    // El cliente tipado de HttpClientFactory necesita un único constructor aplicable.
    public AutorizacionHttp(HttpClient http, ILogger<AutorizacionHttp>? logger = null)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<Result<ContextoDeAutorizacion>> ObtenerAsync(
        Guid usuarioId, string rol, CancellationToken ct = default)
    {
        try
        {
            var ruta = $"internos/autorizacion/contexto/{usuarioId}";
            if (!string.IsNullOrWhiteSpace(rol))
                ruta += $"?roles={Uri.EscapeDataString(rol)}";
            using var respuesta = await _http.GetAsync(ruta, ct);
            if (!respuesta.IsSuccessStatusCode)
            {
                _logger?.LogError("El servicio de autorización respondió {Estado} para {Usuario}.",
                    respuesta.StatusCode, usuarioId);
                return AutorizacionErrors.NoDisponible;
            }

            var contexto = await respuesta.Content.ReadFromJsonAsync<ContextoRemoto>(cancellationToken: ct);
            if (contexto is null)
            {
                _logger?.LogError("El servicio de autorización no devolvió contexto para {Usuario}.", usuarioId);
                return AutorizacionErrors.NoDisponible;
            }

            return new ContextoDeAutorizacion(
                contexto.Activo,
                contexto.Tipo,
                (contexto.Permisos ?? new List<string>()).ToHashSet(StringComparer.Ordinal),
                string.Equals(contexto.Alcance, "Todos", StringComparison.OrdinalIgnoreCase),
                (contexto.Programas ?? new List<Guid>()).Where(p => p != Guid.Empty).ToHashSet());
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            _logger?.LogError(ex, "No se pudo consultar el acceso de {Usuario} en el servicio de autorización.", usuarioId);
            return AutorizacionErrors.NoDisponible;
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
/// Solo Development/Testing con adaptadores simulados: permite configurar overrides por usuario para pruebas y,
/// sin override, deriva permisos base según el rol del JWT y sus programas autorizados.
/// </summary>
public sealed class AutorizacionSimulada : IAutorizacion
{
    private static readonly string[] PermisosBase =
    {
        PermisosDePostulaciones.VerificarPostulaciones,
        PermisosDePostulaciones.AnularResultadoNoElegible,
        PermisosDePostulaciones.PublicarConvocatorias,
        PermisosDePostulaciones.VerDatosSocioeconomicos,
        PermisosDePostulaciones.DeclararConflictoDeInteres
    };

    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly ConcurrentDictionary<Guid, ContextoDeAutorizacion> _contextos = new();
    private readonly ConcurrentDictionary<Guid, Guid[]> _programas = new();

    public AutorizacionSimulada() { }

    public AutorizacionSimulada(IHttpContextAccessor httpContextAccessor) =>
        _httpContextAccessor = httpContextAccessor;

    public void Configurar(Guid usuarioId, ContextoDeAutorizacion contexto) =>
        _contextos[usuarioId] = contexto;

    public void Asignar(Guid usuarioId, params Guid[] programas) =>
        _programas[usuarioId] = programas;

    public Task<Result<ContextoDeAutorizacion>> ObtenerAsync(
        Guid usuarioId, string rol, CancellationToken ct = default)
    {
        if (_contextos.TryGetValue(usuarioId, out var configurado))
            return Task.FromResult(Result.Exito(configurado));

        var programas = _programas.TryGetValue(usuarioId, out var asignados)
            ? asignados.ToHashSet()
            : ProgramasDelJwt();
        var rolNormalizado = (rol ?? string.Empty).Trim();
        var contexto = rolNormalizado switch
        {
            "Coordinador" or "Coordinador de programa" => new ContextoDeAutorizacion(
                true, rolNormalizado, Conjunto(PermisosBase), false, programas),
            "Direccion" => new ContextoDeAutorizacion(
                true, "Direccion", Conjunto(PermisosBase.Where(p => p != PermisosDePostulaciones.VerDatosSocioeconomicos)),
                true, new HashSet<Guid>()),
            "AdministradorFinanciero" => new ContextoDeAutorizacion(
                true, "AdministradorFinanciero",
                Conjunto(PermisosBase.Where(p => p != PermisosDePostulaciones.VerDatosSocioeconomicos)),
                true, new HashSet<Guid>()),
            "MiembroDelComite" => new ContextoDeAutorizacion(
                true, "MiembroDelComite",
                Conjunto(new[] { "EvaluarPostulaciones", PermisosDePostulaciones.VerDatosSocioeconomicos }),
                false, programas),
            _ => ContextoDeAutorizacion.SinAcceso
        };
        return Task.FromResult(Result.Exito(contexto));
    }

    private HashSet<Guid> ProgramasDelJwt()
    {
        var usuario = _httpContextAccessor?.HttpContext?.User;
        if (usuario is null) return new HashSet<Guid>();
        return usuario.FindAll("programas_autorizados")
            .Select(c => Guid.TryParse(c.Value, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
    }

    private static HashSet<string> Conjunto(IEnumerable<string> permisos) =>
        permisos.ToHashSet(StringComparer.Ordinal);
}

/// <summary>Sin servicio de autorización configurado no se puede saber el acceso: 503 fail-closed.</summary>
public sealed class AutorizacionNoDisponible : IAutorizacion
{
    public Task<Result<ContextoDeAutorizacion>> ObtenerAsync(
        Guid usuarioId, string rol, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<ContextoDeAutorizacion>(AutorizacionErrors.NoDisponible));
}
