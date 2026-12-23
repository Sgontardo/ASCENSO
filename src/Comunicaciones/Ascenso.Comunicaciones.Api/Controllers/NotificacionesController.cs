using Ascenso.Comunicaciones.Api.Http;
using Ascenso.Comunicaciones.Api.Seguridad;
using Ascenso.Comunicaciones.Application.Notificaciones;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Comunicaciones.Api.Controllers;

/// <summary>
/// Centro de notificaciones (HU-62). El destinatario es siempre el usuario del JWT, nunca un dato de la solicitud:
/// una notificación ajena responde como no encontrada.
/// </summary>
[ApiController]
[Route("api/comunicaciones/notificaciones")]
[Authorize]
[Produces("application/json")]
public sealed class NotificacionesController : ControllerBase
{
    private readonly ISender _sender;

    public NotificacionesController(ISender sender) => _sender = sender;

    /// <summary>Mis notificaciones: no leídas primero y luego las más recientes.</summary>
    [HttpGet]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]
    [ProducesResponseType(typeof(PaginaDeNotificaciones), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Mias([FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default) =>
        (await _sender.Send(new ObtenerMisNotificaciones(pagina, tamano), ct)).ARespuesta();

    /// <summary>Marca la notificación como leída (idempotente).</summary>
    [HttpPost("{id:guid}/leida")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarcarLeida(Guid id, CancellationToken ct) =>
        (await _sender.Send(new MarcarNotificacionLeida(id), ct)).ARespuesta();
}
