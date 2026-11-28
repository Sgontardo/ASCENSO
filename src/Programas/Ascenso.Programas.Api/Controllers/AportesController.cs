using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Application.Programas.Aportes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// HU-29: aportes y ajustes de un programa y su consulta (design decisión 8). Solo hay rutas para registrar y
/// consultar: los aportes y los ajustes no se modifican ni se borran (CA-29.4).
/// </summary>
[ApiController]
[Produces("application/json")]
[Authorize(Policy = "RequiereFinanzasODireccion2FA")]
public class AportesController : ControllerBase
{
    private readonly ISender _sender;

    public AportesController(ISender sender) => _sender = sender;

    /// <summary>Registra un aporte de un donante Activo; el presupuesto total sube (CA-29.2).</summary>
    [HttpPost("api/programas/{programaId:guid}/aportes")]
    [ProducesResponseType(typeof(AporteNuevoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AporteNuevoDto>> RegistrarAporte(
        Guid programaId, [FromBody] RegistrarAporteRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new RegistrarAporteCommand(
            programaId, request.DonanteId, request.PeriodoAcademicoId, request.Monto,
            request.FechaDelAporte, request.ReferenciaDelAcuerdo), ct);

        return resultado.EsFallo
            ? resultado.ToProblemDetails()
            : Created($"/api/programas/aportes?programaId={programaId}", resultado.Valor);
    }

    /// <summary>Corrige un aporte con un ajuste positivo o negativo y su justificación (FA-4, CA-29.5).</summary>
    [HttpPost("api/programas/{programaId:guid}/aportes/{aporteId:guid}/ajustes")]
    [ProducesResponseType(typeof(AjusteRegistradoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AjusteRegistradoDto>> RegistrarAjuste(
        Guid programaId, Guid aporteId, [FromBody] RegistrarAjusteRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(
            new RegistrarAjusteDeAporteCommand(programaId, aporteId, request.Monto, request.Justificacion), ct);

        return resultado.EsFallo
            ? resultado.ToProblemDetails()
            : Created($"/api/programas/aportes?programaId={programaId}", resultado.Valor);
    }

    /// <summary>Aportes por donante, programa o periodo (al menos uno), con sus ajustes y su neto (CA-29.3).</summary>
    [HttpGet("api/programas/aportes")]
    [ProducesResponseType(typeof(IReadOnlyList<AporteConAjustesDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AporteConAjustesDto>>> Consultar(
        [FromQuery] Guid? donanteId, [FromQuery] Guid? programaId, [FromQuery] Guid? periodoId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerAportesQuery(donanteId, programaId, periodoId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

/// <summary>Cuerpo de <c>POST aportes</c>: el programa va en la ruta; quién lo registra sale del JWT.</summary>
public sealed record RegistrarAporteRequest(
    Guid DonanteId, Guid PeriodoAcademicoId, decimal Monto, DateTimeOffset? FechaDelAporte, string? ReferenciaDelAcuerdo);

/// <summary>Cuerpo de <c>POST ajustes</c>.</summary>
public sealed record RegistrarAjusteRequest(decimal Monto, string? Justificacion);
