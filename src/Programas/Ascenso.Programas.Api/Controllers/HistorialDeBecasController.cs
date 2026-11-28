using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Historial;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>HU-39: historial de postulaciones y becas por persona, programa o periodo, según el alcance del rol.</summary>
[ApiController]
[Route("api/programas/historial")]
[Produces("application/json")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaHistorial)]
public class HistorialDeBecasController : ControllerBase
{
    private readonly ISender _sender;

    public HistorialDeBecasController(ISender sender) => _sender = sender;

    /// <summary>Pasos 1–4: elementos en orden cronológico y, por persona, si tiene beca vigente y de qué cobertura.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(HistorialDeBecasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<HistorialDeBecasDto>> Consultar([FromQuery] string? identificacion, [FromQuery] Guid? programaId,
        [FromQuery] Guid? periodoAcademicoId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new HistorialDeBecasQuery(identificacion, programaId, periodoAcademicoId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}
