using Ascenso.Comunicaciones.Api.Seguridad;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Domain.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Comunicaciones.Api.TiempoReal;

/// <summary>
/// Chat de las consultas en tiempo real (CA-65.2, CA-66.1). El portal se conecta a <c>/hubs/consultas</c> con el JWT
/// (<c>?access_token=</c>) y recibe <c>consultaActualizada</c> con el estado y el mensaje nuevo de sus consultas.
/// El Administrador financiero entra además al grupo de las consultas derivadas.
/// </summary>
[Authorize]
public sealed class HubDeConsultas : Hub
{
    public const string Ruta = "/hubs/consultas";
    public const string MetodoConsultaActualizada = "consultaActualizada";
    public const string GrupoDerivadas = "consultas-derivadas";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole(ClaimsDeAscenso.RolAdministradorFinanciero) == true)
            await Groups.AddToGroupAsync(Context.ConnectionId, GrupoDerivadas);
        await base.OnConnectedAsync();
    }
}

/// <summary>Empuja el cambio a los participantes conectados; si no hay nadie conectado, no pasa nada.</summary>
public sealed class EmisorDeConsultasSignalR : IEmisorDeConsultas
{
    private readonly IHubContext<HubDeConsultas> _hub;

    public EmisorDeConsultasSignalR(IHubContext<HubDeConsultas> hub) => _hub = hub;

    public async Task EmitirAsync(CambioDeConsultaDto cambio, IReadOnlyCollection<UsuarioId> usuarios, bool aLosDerivados,
        CancellationToken ct = default)
    {
        if (usuarios.Count > 0)
            await _hub.Clients.Users(usuarios.Select(u => u.Valor.ToString()).ToList())
                .SendAsync(HubDeConsultas.MetodoConsultaActualizada, cambio, ct);
        if (aLosDerivados)
            await _hub.Clients.Group(HubDeConsultas.GrupoDerivadas).SendAsync(HubDeConsultas.MetodoConsultaActualizada, cambio, ct);
    }
}
