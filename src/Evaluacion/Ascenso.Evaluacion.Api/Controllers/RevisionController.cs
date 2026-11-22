using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Revision;
using Ascenso.Evaluacion.Application.Revision.Cerrar;
using Ascenso.Evaluacion.Application.Revision.Consultas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Revisión del ciclo de evaluación (HU-19, RF-08): avance de revisión por postulación y cierre definitivo del
/// periodo. Solo el Coordinador responsable del programa, con verificación en dos pasos (RF-37, RD-46).
/// </summary>
[ApiController]
[Route("api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/revision")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class RevisionController : ControllerBase
{
    private readonly ISender _sender;

    public RevisionController(ISender sender) => _sender = sender;

    /// <summary>
    /// Avance de revisión del ciclo (CA-19.6, RD-76): cantidades por estado, evaluadores pendientes y si puede
    /// cerrarse. Sin puntuaciones mientras el periodo siga abierto; con evaluaciones Enviadas tras cerrarlo.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(AvanceDeRevisionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ObtenerAvance(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerAvanceDeRevision(programaId, cicloId), ct)).ARespuesta();

    /// <summary>
    /// Cierra definitivamente el periodo de revisión del ciclo (CA-19.1, FA-1, FA-2, RD-71 a RD-74, RD-77).
    /// 422 si existen evaluaciones pendientes, postulaciones bajo el mínimo, la revisión no inició o ya cerró.
    /// </summary>
    [HttpPost("cierre")]
    [ProducesResponseType(typeof(PeriodoCerradoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Cerrar(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new CerrarPeriodoDeRevision(programaId, cicloId), ct)).ARespuesta();
}
