using Ascenso.Comunicaciones.Api.Http;
using Ascenso.Comunicaciones.Api.Seguridad;
using Ascenso.Comunicaciones.Application.Recordatorios;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Comunicaciones.Api.Controllers;

/// <summary>
/// Días de antelación de los recordatorios de un programa (HU-63 FA-2, CA-63.3). Los cambia el Coordinador
/// responsable del programa o la Dirección; el cambio aplica desde el día siguiente.
/// </summary>
[ApiController]
[Route("api/comunicaciones/programas/{programaId:guid}/politica-de-comunicacion")]
[Authorize(Roles = ClaimsDeAscenso.RolCoordinador + "," + ClaimsDeAscenso.RolDireccion)]
[Produces("application/json")]
public sealed class PoliticaDeComunicacionController : ControllerBase
{
    private readonly ISender _sender;

    public PoliticaDeComunicacionController(ISender sender) => _sender = sender;

    /// <summary>Antelaciones de hoy y, si hay un cambio programado, las que rigen desde <c>vigenteDesde</c>.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PoliticaDeComunicacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid programaId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerPoliticaDeComunicacion(programaId), ct)).ARespuesta();

    /// <summary>Cambia los días de antelación: entre 1 y 5 valores de 1 a 90, sin repetidos.</summary>
    [HttpPut("antelaciones")]
    [ProducesResponseType(typeof(PoliticaDeComunicacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CambiarAntelaciones(Guid programaId, [FromBody] SolicitudDeAntelaciones solicitud, CancellationToken ct) =>
        (await _sender.Send(new CambiarAntelacionesDelPrograma(programaId, solicitud.Dias), ct)).ARespuesta();

    /// <summary>HU-64 FA-4: horas de antelación de los recordatorios al comité (72 y 24 por defecto). Rige de inmediato.</summary>
    [HttpPut("antelaciones-del-comite")]
    [ProducesResponseType(typeof(PoliticaDeComunicacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CambiarAntelacionesDelComite(Guid programaId, [FromBody] SolicitudDeHorasDelComite solicitud, CancellationToken ct) =>
        (await _sender.Send(new CambiarAntelacionesDelComite(programaId, solicitud.Horas), ct)).ARespuesta();

    /// <summary>HU-66 FA-1: días hábiles que una consulta puede seguir Abierta antes de resaltarla y avisar (2 por defecto).</summary>
    [HttpPut("dias-sin-respuesta")]
    [ProducesResponseType(typeof(PoliticaDeComunicacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CambiarDiasSinRespuesta(Guid programaId, [FromBody] SolicitudDeDiasSinRespuesta solicitud, CancellationToken ct) =>
        (await _sender.Send(new CambiarDiasSinRespuestaDelPrograma(programaId, solicitud.Dias), ct)).ARespuesta();
}

public sealed record SolicitudDeDiasSinRespuesta(int Dias);

public sealed record SolicitudDeAntelaciones(IReadOnlyList<int>? Dias);

public sealed record SolicitudDeHorasDelComite(IReadOnlyList<int>? Horas);
