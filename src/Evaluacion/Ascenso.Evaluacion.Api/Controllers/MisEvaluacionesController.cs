using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Consultas;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Evaluaciones del Miembro del comité que inicia sesión (HU-17, RF-06): su bandeja, la declaración de conflicto de
/// interés y el expediente, que solo se entrega después de declarar sin conflicto (CA-17.1). Exige el rol de Miembro
/// del comité y verificación en dos pasos; una evaluación ajena o inexistente responde 404 (RD-56).
/// </summary>
[ApiController]
[Route("api/evaluacion/mis-evaluaciones")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaEvaluadorDelComite)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public sealed class MisEvaluacionesController : ControllerBase
{
    private readonly ISender _sender;

    public MisEvaluacionesController(ISender sender) => _sender = sender;

    /// <summary>Bandeja: evaluaciones no Anuladas de todos sus programas, con nombre, universidad y carrera (RD-60).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MiEvaluacionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ObtenerBandeja(CancellationToken ct) =>
        (await _sender.Send(new ObtenerMiBandeja(), ct)).ARespuesta();

    /// <summary>Una evaluación propia, con el estado de la declaración y si ya puede ver el expediente (paso 2).</summary>
    [HttpGet("{evaluacionId:guid}")]
    [ProducesResponseType(typeof(MiEvaluacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid evaluacionId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerMiEvaluacion(evaluacionId), ct)).ARespuesta();

    /// <summary>
    /// Expediente y rúbrica para evaluar (paso 5). 422 mientras no haya declaración sin conflicto o si la evaluación
    /// está Anulada (CA-17.1).
    /// </summary>
    [HttpGet("{evaluacionId:guid}/expediente")]
    [ProducesResponseType(typeof(ExpedienteParaEvaluarDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObtenerExpediente(Guid evaluacionId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerExpedienteDeMiEvaluacion(evaluacionId), ct)).ARespuesta();

    /// <summary>Declara que no tiene conflicto de interés con el postulante (pasos 3 y 4, CA-17.2). Es única (RD-57).</summary>
    [HttpPost("{evaluacionId:guid}/declaracion-sin-conflicto")]
    [ProducesResponseType(typeof(DeclaracionRegistradaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeclararSinConflicto(Guid evaluacionId, CancellationToken ct) =>
        (await _sender.Send(new DeclararSinConflicto(evaluacionId), ct)).ARespuesta();

    /// <summary>
    /// Declara conflicto de interés con su causa y explicación (FA-1, FA-2, CA-17.3, CA-17.4). Anula la evaluación y no
    /// se puede deshacer (RD-58); la confirmación previa la hace la interfaz.
    /// </summary>
    [HttpPost("{evaluacionId:guid}/declaracion-de-conflicto")]
    [ProducesResponseType(typeof(DeclaracionRegistradaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeclararConflicto(
        Guid evaluacionId, [FromBody] DeclaracionDeConflictoSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new DeclararConflictoDeInteres(evaluacionId, solicitud.Causa, solicitud.Explicacion), ct))
        .ARespuesta();
}

/// <summary>
/// Causa: Parentesco, RelacionAcademica, RelacionLaboral, RelacionPersonal u Otra. La explicación es obligatoria
/// para cualquier causa (RD-59).
/// </summary>
public sealed record DeclaracionDeConflictoSolicitud(string? Causa, string? Explicacion);
