using Microsoft.AspNetCore.RateLimiting;
using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

/// <summary>
/// Separado de DatosDePagoController: los [Authorize] de clase y de método se combinan con AND,
/// y en un mismo controlador nadie podría ser a la vez Becario y AdministradorFinanciero.
/// El becario objetivo sale de la ruta; el actor y su 2FA, del token.
/// </summary>
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/desembolsos/becarios/{becarioId:guid}/datos-de-pago")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
public sealed class DatosDePagoFinanzasController : ControllerBase
{
    private readonly ISender _sender;

    public DatosDePagoFinanzasController(ISender sender) => _sender = sender;

    [HttpPost("modificacion/solicitud")]
    [EnableRateLimiting(ConfiguracionDeRateLimiting.Solicitud)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(EmisionDeOtp), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SolicitarModificacion(
        Guid becarioId, [FromBody] SolicitudDeModificacionHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(comoFinanzas: true, becarioIdObjetivo: becarioId), ct))
            .ARespuestaAceptada();
    }

    [HttpPost("modificacion/confirmacion")]
    [EnableRateLimiting(ConfiguracionDeRateLimiting.Confirmacion)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(DatosDePagoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ConfirmarModificacion(
        Guid becarioId, [FromBody] ConfirmacionDeModificacionHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(comoFinanzas: true, becarioIdObjetivo: becarioId), ct))
            .ARespuesta();
    }

    [HttpGet("historial")]
    [ProducesResponseType(typeof(HistorialDatosDePagoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Historial(Guid becarioId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerHistorialDeDatosDePago(ComoFinanzas: true, BecarioIdObjetivo: becarioId), ct))
            .ARespuesta();
}
