using System.Collections.Concurrent;
using System.Net.Http.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Comun;
using Microsoft.Extensions.Logging;

namespace Ascenso.Reporteria.Infrastructure.Autorizacion;

/// <summary>
/// Servicio de autorización del Área 7 (HU-77): <c>GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{id}?roles=...</c>.
/// Si no responde, 503: sin saber el alcance no se muestra nada.
/// </summary>
internal sealed class AutorizacionHttp : IAutorizacion
{
    public const string ClaveUrl = "AREA7_AUTORIZACION_URL";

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
                return ContextoDeAcceso.SinAcceso;
            return new ContextoDeAcceso(contexto.Activo, (contexto.Permisos ?? new List<string>()).ToHashSet(),
                string.Equals(contexto.Alcance, "Todos", StringComparison.OrdinalIgnoreCase),
                contexto.Programas ?? new List<Guid>());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                   && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo consultar el acceso de {Usuario} en el servicio de autorización.", usuario);
            return AutorizacionErrors.NoDisponible;
        }
    }

    private sealed record ContextoRemoto(bool Activo, List<string>? Permisos, string? Alcance, List<Guid>? Programas);
}

/// <summary>
/// Solo Development y pruebas, con los permisos base de la HU-76: la Dirección consulta la bitácora de todo y exporta
/// para auditoría genera reportes de impacto y ve el consolidado institucional; el Administrador financiero exporta para auditoría; un Coordinador consulta la bitácora de los
/// programas que se le asignen (<see cref="Asignar"/>); los demás roles, nada.
/// </summary>
public sealed class AutorizacionSimulada : IAutorizacion
{
    public const string ClaveUsar = "Autorizacion:UsarSimulado";

    private readonly ConcurrentDictionary<Guid, Guid[]> _programas = new();

    public void Asignar(Guid coordinador, params Guid[] programas) => _programas[coordinador] = programas;

    public Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default) =>
        Task.FromResult(Result.Exito(rol switch
        {
            "Direccion" => new ContextoDeAcceso(true,
                new HashSet<string>
                {
                    PermisosDeReporteria.ConsultarBitacora, PermisosDeReporteria.ExportarParaAuditoria,
                    PermisosDeReporteria.GenerarReporteDeImpacto, PermisosDeReporteria.VerConsolidadoInstitucional,
                    PermisosDeReporteria.VerPanelDeIndicadores
                }, true,
                Array.Empty<Guid>()),
            "AdministradorFinanciero" => new ContextoDeAcceso(true,
                new HashSet<string> { PermisosDeReporteria.ExportarParaAuditoria }, true, Array.Empty<Guid>()),
            "Coordinador" => new ContextoDeAcceso(true, new HashSet<string> { PermisosDeReporteria.ConsultarBitacora }, false,
                _programas.GetValueOrDefault(usuario.Valor) ?? Array.Empty<Guid>()),
            _ => ContextoDeAcceso.SinAcceso
        }));
}

/// <summary>Sin servicio de autorización configurado no se puede saber el acceso: 503.</summary>
internal sealed class AutorizacionNoDisponible : IAutorizacion
{
    public Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<ContextoDeAcceso>(AutorizacionErrors.NoDisponible));
}
