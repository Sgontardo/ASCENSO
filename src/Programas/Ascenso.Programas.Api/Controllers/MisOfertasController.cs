using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Ofertas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>HU-35: el postulante consulta y responde su oferta de beca.</summary>
[ApiController]
[Route("api/programas/ofertas/{id:guid}")]
[Produces("application/json")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPostulante)]
public class MisOfertasController : ControllerBase
{
    private readonly ISender _sender;

    public MisOfertasController(ISender sender) => _sender = sender;

    /// <summary>Pasos 1–2: monto, duración, condiciones, compromiso, fecha límite y carta (404 si no es suya).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(MiOfertaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MiOfertaDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new MiOfertaQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    [HttpGet("carta")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Carta(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new CartaDeMiOfertaQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : File(resultado.Valor, "application/pdf", $"carta-de-otorgamiento-{id}.pdf");
    }

    /// <summary>Pasos 3–8: acepta la oferta (antes de la fecha límite y sin doble beneficio).</summary>
    [HttpPost("aceptacion")]
    [EscrituraDeOtorgamiento]
    [ProducesResponseType(typeof(AceptacionDeOfertaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AceptacionDeOfertaDto>> Aceptar(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new AceptarOfertaCommand(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>FA-2: rechaza la oferta con un motivo opcional; se libera la reserva.</summary>
    [HttpPost("rechazo")]
    [EscrituraDeOtorgamiento]
    [ProducesResponseType(typeof(RechazoDeOfertaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RechazoDeOfertaDto>> Rechazar(Guid id, [FromBody] RechazarOfertaRequest? request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new RechazarOfertaCommand(id, request?.Motivo), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

public sealed record RechazarOfertaRequest(string? Motivo);
