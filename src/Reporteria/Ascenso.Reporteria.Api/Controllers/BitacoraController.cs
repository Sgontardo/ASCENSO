using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Domain.Bitacora;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Bitácora de auditoría (HU-70). No existe edición ni borrado para ningún rol, incluida la Dirección: cualquier
/// PUT, PATCH o DELETE responde 405 y queda registrado como <c>IntentoDeAlteracionDeBitacora</c> con quien lo intentó
/// (CA-70.3, FA-2). La consulta llega con la HU-71.
/// </summary>
[ApiController]
[Route("api/reporteria/bitacora")]
[Authorize]
[Produces("application/json")]
public sealed class BitacoraController : ControllerBase
{
    private readonly ISender _mediador;

    public BitacoraController(ISender mediador) => _mediador = mediador;

    [AcceptVerbs("PUT", "PATCH", "DELETE")]
    [Route("")]
    [Route("{**resto}")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status405MethodNotAllowed)]
    public async Task<IActionResult> RechazarAlteracion(CancellationToken ct)
    {
        var registro = await _mediador.Send(new RegistrarIntentoDeAlteracion(Request.Method, Request.Path.Value ?? string.Empty), ct);
        if (registro.EsFallo)
            return registro.ARespuesta();

        Response.Headers.Allow = "GET";
        return new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status405MethodNotAllowed,
            Title = BitacoraErrors.Inmutable.Codigo,
            Detail = BitacoraErrors.Inmutable.Descripcion
        })
        {
            StatusCode = StatusCodes.Status405MethodNotAllowed,
            ContentTypes = { "application/problem+json" }
        };
    }
}
