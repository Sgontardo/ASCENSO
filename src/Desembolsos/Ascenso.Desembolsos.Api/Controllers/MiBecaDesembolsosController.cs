using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application.Desembolsos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

/// <summary>Consulta de calendario y estado de desembolsos del Becario autenticado (HU-49).</summary>
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/desembolsos/mi-beca/desembolsos")]
[Produces("application/json")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
public sealed class MiBecaDesembolsosController : ControllerBase
{
    private readonly ISender _sender;

    public MiBecaDesembolsosController(ISender sender) => _sender = sender;

    /// <summary>Devuelve el calendario y estado de los desembolsos de la beca del Becario autenticado para un periodo.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(MisDesembolsosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener([FromQuery] string? periodo, CancellationToken ct) =>
        (await _sender.Send(new ObtenerMisDesembolsos(periodo), ct)).ARespuesta();
}
