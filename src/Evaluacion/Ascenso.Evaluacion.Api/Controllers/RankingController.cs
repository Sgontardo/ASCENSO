using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Rankings.Consultas;
using Ascenso.Evaluacion.Application.Rankings.Emitir;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Consolidación y emisión del ranking de postulaciones del ciclo (HU-20, RF-09, RF-10).
/// Solo el Coordinador responsable del programa, con verificación en dos pasos (RF-37, RD-46).
/// </summary>
[ApiController]
[Route("api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class RankingController : ControllerBase
{
    private readonly ISender _sender;

    public RankingController(ISender sender) => _sender = sender;

    /// <summary>Consulta el ranking actual del ciclo (Preliminar o Emitido) con posiciones, casos límite y alertas.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(RankingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerRanking(programaId, cicloId), ct)).ARespuesta();

    /// <summary>
    /// Consolida las evaluaciones Enviadas y crea o recalcula el ranking Preliminar del ciclo (CA-20.1 a CA-20.4,
    /// FA-1, FA-3 a FA-6). 422 si la revisión sigue abierta o si el ranking ya está Emitido (CA-20.7).
    /// </summary>
    [HttpPost("consolidacion")]
    [ProducesResponseType(typeof(RankingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Consolidar(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ConsolidarEvaluaciones(programaId, cicloId), ct)).ARespuesta();

    /// <summary>
    /// Emite definitivamente el ranking Preliminar con la fecha de vigencia de la lista de espera (CA-20.5 a CA-20.7,
    /// FA-2, FA-3). 422 si hay discrepancias o empates en el corte sin resolver, o si ya fue emitido.
    /// </summary>
    [HttpPost("emision")]
    [ProducesResponseType(typeof(RankingEmitidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Emitir(
        Guid programaId, Guid cicloId, [FromBody] EmitirRankingSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new EmitirRanking(programaId, cicloId, solicitud.VigenciaListaDeEspera), ct)).ARespuesta();
}

/// <summary>Fecha de vigencia de la lista de espera al emitir el ranking (futura respecto a hoy, RD-85).</summary>
public sealed record EmitirRankingSolicitud(DateOnly VigenciaListaDeEspera);
