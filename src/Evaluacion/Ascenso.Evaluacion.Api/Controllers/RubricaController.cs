using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Application.Rubricas.Consultas;
using Ascenso.Evaluacion.Application.Rubricas.GuardarRubrica;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Rúbrica de evaluación de un ciclo de postulación (HU-15, RF-07). Solo el Coordinador del programa, con
/// verificación en dos pasos (CA-15.6). Si el ciclo no existe o es de otro programa, responde 404 (RD-46).
/// </summary>
[ApiController]
[Route("api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/rubrica")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class RubricaController : ControllerBase
{
    private readonly ISender _sender;

    public RubricaController(ISender sender) => _sender = sender;

    /// <summary>La rúbrica del ciclo; si aún no se guardó, un Borrador vacío. Indica si hay una anterior para copiar (pasos 1–2).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(RubricaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerRubricaDelCiclo(programaId, cicloId), ct)).ARespuesta();

    /// <summary>
    /// La rúbrica del ciclo anterior del programa, para usarla como punto de partida (paso 2, RD-45). No cambia nada;
    /// 204 si no hay ninguna.
    /// </summary>
    [HttpGet("ciclo-anterior")]
    [ProducesResponseType(typeof(RubricaAnteriorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ObtenerDelCicloAnterior(Guid programaId, Guid cicloId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerRubricaDelCicloAnterior(programaId, cicloId), ct);
        if (resultado.EsFallo)
            return ResultadoHttp.Problema(resultado.Error);
        return resultado.Valor is null ? NoContent() : Ok(resultado.Valor);
    }

    /// <summary>
    /// Guarda la rúbrica completa: la deja Vigente o la modifica hasta la primera asignación (pasos 5–7, FA-1 a FA-4).
    /// Una definición inválida responde 422 y no cambia nada; una rúbrica Congelada, 422.
    /// </summary>
    [HttpPut]
    [ProducesResponseType(typeof(RubricaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Guardar(
        Guid programaId, Guid cicloId, [FromBody] GuardarRubricaSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new GuardarRubricaDelCiclo(
            programaId, cicloId, solicitud.Criterios, solicitud.UmbralDeDiscrepancia, solicitud.PuntajeMinimoDeAprobacion), ct))
        .ARespuesta();
}

/// <summary>Rúbrica completa que envía el Coordinador; el puntaje mínimo de aprobación es opcional (RD-08).</summary>
public sealed record GuardarRubricaSolicitud(
    IReadOnlyList<CriterioSolicitado>? Criterios,
    decimal? UmbralDeDiscrepancia,
    decimal? PuntajeMinimoDeAprobacion);
