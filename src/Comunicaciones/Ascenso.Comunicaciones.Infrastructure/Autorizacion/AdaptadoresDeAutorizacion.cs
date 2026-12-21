using System.Collections.Concurrent;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Autorizacion;

/// <summary>
/// Servicio de autorización del Área 7 (HU-76 / HU-77):
/// <c>GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{id}?roles=...</c>. Se consulta en cada operación
/// (sin caché local, I-T4); si no responde o responde inválido, 503: sin saber el alcance no se autoriza nada.
/// </summary>
internal sealed class AutorizacionHttp : IAutorizacion
{
    public const string ClaveUrl = "AREA7_AUTORIZACION_URL";
    public const string ClaveUrlRespaldo = "COMUNICACIONES_ADMINISTRACION_URL";

    private readonly HttpClient _http;
    private readonly ILogger<AutorizacionHttp> _logger;

    public AutorizacionHttp(HttpClient http, ILogger<AutorizacionHttp> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default)
    {
        try
        {
            var contexto = await _http.GetFromJsonAsync<ContextoRemoto>(
                $"internos/autorizacion/contexto/{usuario.Valor}?roles={Uri.EscapeDataString(rol)}", ct);
            if (contexto is null)
            {
                _logger.LogError("El servicio de autorización no devolvió contexto para {Usuario}.", usuario);
                return AutorizacionErrors.NoDisponible;
            }

            return new ContextoDeAcceso(
                contexto.Activo,
                contexto.Tipo,
                (contexto.Permisos ?? new List<string>()).ToHashSet(StringComparer.Ordinal),
                string.Equals(contexto.Alcance, "Todos", StringComparison.OrdinalIgnoreCase),
                contexto.Programas ?? new List<Guid>(),
                (contexto.PersonasConConflicto ?? new List<Guid>()).ToHashSet(),
                (contexto.PostulantesComoAlterno ?? new List<Guid>()).ToHashSet());
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                       or NotSupportedException) && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo consultar el acceso de {Usuario} en el servicio de autorización.", usuario);
            return AutorizacionErrors.NoDisponible;
        }
    }

    private sealed record ContextoRemoto(
        bool Activo,
        string? Tipo,
        List<string>? Permisos,
        string? Alcance,
        List<Guid>? Programas,
        List<Guid>? PersonasConConflicto,
        List<Guid>? PostulantesComoAlterno);
}

/// <summary>
/// Solo Development y pruebas: permisos base del Área 6 (HU-76). <see cref="Asignar"/> da alcance a un Coordinador
/// sobre sus programas y <see cref="Configurar"/> define un contexto completo (tipos PersonalInterno, revocaciones,
/// conflictos/alternos simulados). Los demás roles no tienen acceso.
/// </summary>
public sealed class AutorizacionSimulada : IAutorizacion
{
    public const string ClaveUsar = "Autorizacion:UsarSimulado";

    private readonly ConcurrentDictionary<Guid, Guid[]> _programas = new();
    private readonly ConcurrentDictionary<Guid, ContextoDeAcceso> _contextos = new();

    public void Asignar(Guid coordinador, params Guid[] programas) => _programas[coordinador] = programas;

    public void Configurar(Guid usuario, ContextoDeAcceso contexto) => _contextos[usuario] = contexto;

    public Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default)
    {
        if (_contextos.TryGetValue(usuario.Valor, out var configurado))
            return Task.FromResult(Result.Exito(configurado));

        return Task.FromResult(Result.Exito(rol switch
        {
            "Direccion" => new ContextoDeAcceso(true, "Direccion",
                new HashSet<string> { PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma },
                true, Array.Empty<Guid>()),
            "Coordinador" => new ContextoDeAcceso(true, "Coordinador",
                new HashSet<string>
                {
                    PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma, PermisosDeComunicaciones.ResponderConsultas
                },
                false, _programas.GetValueOrDefault(usuario.Valor) ?? Array.Empty<Guid>()),
            "AdministradorFinanciero" => new ContextoDeAcceso(true, "AdministradorFinanciero",
                new HashSet<string> { PermisosDeComunicaciones.ResponderConsultas },
                true, Array.Empty<Guid>()),
            _ => ContextoDeAcceso.SinAcceso
        }));
    }
}

/// <summary>Sin servicio de autorización configurado no se puede saber el acceso: 503.</summary>
internal sealed class AutorizacionNoDisponible : IAutorizacion
{
    public Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<ContextoDeAcceso>(AutorizacionErrors.NoDisponible));
}
