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

/// <summary>Sin reglas de negocio: traduce HTTP a casos de uso. El becario sale del token, nunca de la URL.</summary>
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/desembolsos/mi-beca/datos-de-pago")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
public sealed class DatosDePagoController : ControllerBase
{
    private readonly ISender _sender;

    public DatosDePagoController(ISender sender) => _sender = sender;

    [HttpPost]
    [ProducesResponseType(typeof(DatosDePagoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Registrar([FromBody] RegistrarDatosDePago? comando, CancellationToken ct)
    {
        if (comando is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        var resultado = await _sender.Send(comando, ct);
        return resultado.EsExito
            ? CreatedAtAction(nameof(Obtener), resultado.Valor)
            : ResultadoHttp.Problema(resultado.Error);
    }

    [HttpGet]
    [ProducesResponseType(typeof(DatosDePagoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(CancellationToken ct) =>
        (await _sender.Send(new ObtenerMisDatosDePago(), ct)).ARespuesta();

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
        [FromBody] SolicitudDeModificacionHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(comoFinanzas: false, becarioIdObjetivo: null), ct))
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
        [FromBody] ConfirmacionDeModificacionHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(comoFinanzas: false, becarioIdObjetivo: null), ct))
            .ARespuesta();
    }

    [HttpGet("historial")]
    [ProducesResponseType(typeof(HistorialDatosDePagoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Historial(CancellationToken ct) =>
        (await _sender.Send(new ObtenerHistorialDeDatosDePago(), ct)).ARespuesta();
}
