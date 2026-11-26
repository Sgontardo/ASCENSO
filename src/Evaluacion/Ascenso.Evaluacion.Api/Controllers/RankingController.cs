using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Rankings.Consultas;
using Ascenso.Evaluacion.Application.Rankings.Discrepancias;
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

    /// <summary>
    /// Consulta la discrepancia de una postulación con sus evaluaciones Enviadas y las formas de resolución
    /// disponibles (HU-22 paso 1, FA-3). Exige JWT, rol Coordinador con 2FA y programa a cargo; 403 si el
    /// Coordinador tiene conflicto con el postulante.
    /// </summary>
    [HttpGet("postulaciones/{postulacionId:guid}/discrepancia")]
    [ProducesResponseType(typeof(DiscrepanciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerDiscrepancia(
        Guid programaId, Guid cicloId, Guid postulacionId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerDiscrepancia(programaId, cicloId, postulacionId), ct)).ARespuesta();

    /// <summary>
    /// Pide una evaluación adicional a un miembro elegible con una fecha límite propia futura (HU-22 pasos 2 y 3,
    /// RD-91). Exige JWT, rol Coordinador con 2FA, programa a cargo y ausencia de conflicto; 422 si el ranking no está
    /// Preliminar, no hay marca, ya existe una adicional vigente o el miembro no es elegible; 409 si otra persona
    /// modificó el caso.
    /// </summary>
    [HttpPost("postulaciones/{postulacionId:guid}/evaluaciones-adicionales")]
    [ProducesResponseType(typeof(EvaluacionAdicionalSolicitadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PedirEvaluacionAdicional(
        Guid programaId, Guid cicloId, Guid postulacionId,
        [FromBody] EvaluacionAdicionalSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new PedirEvaluacionAdicional(
            programaId, cicloId, postulacionId, solicitud.EvaluadorId, solicitud.FechaLimite), ct)).ARespuesta();

    /// <summary>
    /// Confirma el puntaje consolidado con una justificación no vacía, sin cambiar el consolidado ni las evaluaciones
    /// (HU-22 FA-1, CA-22.2). Exige JWT, rol Coordinador con 2FA, programa a cargo y ausencia de conflicto; 422 sin
    /// justificación, sin marca, con el ranking Emitido o con una adicional vigente; 400 si falta la justificación o
    /// supera 1000 caracteres.
    /// </summary>
    [HttpPost("postulaciones/{postulacionId:guid}/confirmacion-puntaje")]
    [ProducesResponseType(typeof(DiscrepanciaResueltaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmarPuntajeEnDiscrepancia(
        Guid programaId, Guid cicloId, Guid postulacionId,
        [FromBody] ConfirmacionDePuntajeSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new ConfirmarPuntajeEnDiscrepancia(
            programaId, cicloId, postulacionId, solicitud.Justificacion), ct)).ARespuesta();
}

/// <summary>Fecha de vigencia de la lista de espera al emitir el ranking (futura respecto a hoy, RD-85).</summary>
public sealed record EmitirRankingSolicitud(DateOnly VigenciaListaDeEspera);

/// <summary>Evaluador elegido y fecha límite propia y futura de la evaluación adicional (HU-22 paso 2).</summary>
public sealed record EvaluacionAdicionalSolicitud(Guid EvaluadorId, DateTimeOffset FechaLimite);

/// <summary>Justificación de la decisión sobre la discrepancia (no vacía, máximo 1000 caracteres, HU-22 FA-1).</summary>
public sealed record ConfirmacionDePuntajeSolicitud(string? Justificacion);
