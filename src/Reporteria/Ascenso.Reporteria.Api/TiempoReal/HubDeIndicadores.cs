using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Institucional;
using Ascenso.Reporteria.Domain.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Reporteria.Api.TiempoReal;

/// <summary>
/// Panel de indicadores en tiempo real (HU-80, CA-80.2). El portal se conecta a <c>/hubs/indicadores</c> con el JWT
/// (<c>?access_token=</c> en WebSockets) y recibe <c>indicadoresActualizados</c> con la hora de los datos; entonces vuelve a
/// pedir <c>GET api/reporteria/panel-de-indicadores</c> con sus filtros. Si se cae la conexión, el portal muestra
/// "Datos actualizados a las HH:MM", reintenta y al reconectar pide el panel completo (CA-80.6).
/// </summary>
[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
public sealed class HubDeIndicadores : Hub
{
    public const string Ruta = "/hubs/indicadores";
    public const string Grupo = "panel-de-indicadores";
    public const string MetodoIndicadoresActualizados = "indicadoresActualizados";

    private readonly IAutorizacion _autorizacion;

    public HubDeIndicadores(IAutorizacion autorizacion) => _autorizacion = autorizacion;

    /// <summary>Sin el permiso VerPanelDeIndicadores la conexión se cierra (FA-4).</summary>
    public override async Task OnConnectedAsync()
    {
        var usuario = Context.User;
        if (usuario is null || !Guid.TryParse(usuario.FindFirst(ClaimsDeAscenso.Sujeto)?.Value, out var id))
        {
            Context.Abort();
            return;
        }
        var contexto = await _autorizacion.ObtenerAsync(new UsuarioId(id), ContextoDeUsuarioMiddleware.RolDe(usuario), Context.ConnectionAborted);
        if (contexto.EsFallo || !contexto.Valor.Tiene(PermisosDeReporteria.VerPanelDeIndicadores))
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, Grupo, Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}

/// <summary>
/// Revisa cada pocos segundos (<c>PanelDeIndicadores:SegundosEntreRevisiones</c>, 2 por defecto) si las proyecciones
/// aplicaron eventos nuevos y, si es así, avisa a los paneles abiertos. Lee solo el modelo de lectura (CA-80.5).
/// </summary>
public sealed class EmisorDelPanel : BackgroundService
{
    private readonly IServiceScopeFactory _alcances;
    private readonly IHubContext<HubDeIndicadores> _hub;
    private readonly ILogger<EmisorDelPanel> _logger;
    private readonly TimeSpan _intervalo;
    private DateTimeOffset? _ultima;

    public EmisorDelPanel(IServiceScopeFactory alcances, IHubContext<HubDeIndicadores> hub, IConfiguration configuracion,
        ILogger<EmisorDelPanel> logger)
    {
        _alcances = alcances;
        _hub = hub;
        _logger = logger;
        _intervalo = TimeSpan.FromSeconds(Math.Max(1, configuracion.GetValue<int?>("PanelDeIndicadores:SegundosEntreRevisiones") ?? 2));
    }

    /// <summary>Devuelve true si avisó a los paneles.</summary>
    public async Task<bool> RevisarAsync(CancellationToken ct = default)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var actualizadoEn = await alcance.ServiceProvider.GetRequiredService<IConsultaInstitucional>().ActualizadoEnAsync(ct);
        if (actualizadoEn is null || actualizadoEn == _ultima) return false;
        _ultima = actualizadoEn;
        await _hub.Clients.Group(HubDeIndicadores.Grupo).SendAsync(HubDeIndicadores.MetodoIndicadoresActualizados, new { actualizadoEn }, ct);
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        using var reloj = new PeriodicTimer(_intervalo);
        while (await reloj.WaitForNextTickAsync(detener))
        {
            try
            {
                await RevisarAsync(detener);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                _logger.LogWarning(error, "No se pudo revisar si el panel de indicadores cambió; se reintenta.");
            }
        }
    }
}
