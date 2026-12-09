using Ascenso.Comunicaciones.Api.Seguridad;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Comunicaciones.Api.TiempoReal;

/// <summary>
/// Centro de notificaciones en tiempo real (CA-62.4). El portal se conecta a <c>/hubs/notificaciones</c> con el JWT de
/// Keycloak (<c>?access_token=</c>) y recibe <c>notificacionNueva</c> con la notificación, sin recargar.
/// </summary>
[Authorize]
public sealed class HubDeNotificaciones : Hub
{
    public const string Ruta = "/hubs/notificaciones";
    public const string MetodoNotificacionNueva = "notificacionNueva";
}

/// <summary>Cada conexión pertenece al usuario del "sub" del JWT: se le empujan solo sus notificaciones.</summary>
public sealed class ProveedorDeIdDeUsuario : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext conexion) => conexion.User?.FindFirst(ClaimsDeAscenso.Sujeto)?.Value;
}

/// <summary>Empuja la notificación al usuario si está conectado; si no lo está, no pasa nada.</summary>
public sealed class EmisorSignalR : IEmisorEnTiempoReal
{
    private readonly IHubContext<HubDeNotificaciones> _hub;

    public EmisorSignalR(IHubContext<HubDeNotificaciones> hub) => _hub = hub;

    public Task EmitirAsync(UsuarioId destinatario, NotificacionDto notificacion, CancellationToken ct = default) =>
        _hub.Clients.User(destinatario.Valor.ToString()).SendAsync(HubDeNotificaciones.MetodoNotificacionNueva, notificacion, ct);
}
