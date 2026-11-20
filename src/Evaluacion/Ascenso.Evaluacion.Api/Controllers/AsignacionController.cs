using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.Asignaciones.Asignar;
using Ascenso.Evaluacion.Application.Asignaciones.Consultas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Asignación de evaluadores de un ciclo de postulación (HU-16, RF-06). Solo el Coordinador del programa, con
/// verificación en dos pasos. Si el ciclo no existe o es de otro programa, responde 404 (RD-46).
/// </summary>
[ApiController]
[Route("api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/asignaciones")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class AsignacionController : ControllerBase
{
    private readonly ISender _sender;

    public AsignacionController(ISender sender) => _sender = sender;

    /// <summary>
    /// Bandeja de asignación (pasos 1 a 3): estado de la rúbrica, si es la primera asignación (pide la fecha
    /// límite), y las postulaciones En evaluación con sus válidas, Anuladas, mínimo y "Requiere reasignación".
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(BandejaDeAsignacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ObtenerBandeja(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerBandejaDeAsignacion(programaId, cicloId), ct)).ARespuesta();

    /// <summary>
    /// Miembros activos del comité sin conflicto con el postulante en el ciclo y sin evaluación previa de la
    /// postulación (paso 5, CA-16.4). Si no hay ninguno, lo indica en el mensaje (FA-4).
    /// </summary>
    [HttpGet("postulaciones/{postulacionId:guid}/evaluadores-disponibles")]
    [ProducesResponseType(typeof(EvaluadoresDisponiblesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObtenerEvaluadoresDisponibles(
        Guid programaId, Guid cicloId, Guid postulacionId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerEvaluadoresDisponibles(programaId, cicloId, postulacionId), ct)).ARespuesta();

    /// <summary>
    /// Asigna una o varias postulaciones (pasos 4 a 9). La fecha límite de revisión es obligatoria solo en la
    /// primera asignación del ciclo. Si una postulación no cumple, no se asigna ninguna y responde 422 (RD-49).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(AsignacionRealizadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Asignar(
        Guid programaId, Guid cicloId, [FromBody] AsignarEvaluadoresSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new AsignarEvaluadores(
            programaId, cicloId, solicitud.FechaLimiteDeRevision, solicitud.Asignaciones), ct))
        .ARespuesta();
}

/// <summary>Postulaciones con sus evaluadores; la fecha límite solo se usa en la primera asignación (RD-47).</summary>
public sealed record AsignarEvaluadoresSolicitud(
    DateTimeOffset? FechaLimiteDeRevision,
    IReadOnlyList<AsignacionSolicitada>? Asignaciones);
