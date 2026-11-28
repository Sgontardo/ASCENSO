using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Application.Programas.Revisar;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// HU-28: revisión de la configuración por la Dirección (design decisión 7). Solo mapea HTTP ↔ MediatR.
/// Bandeja, resumen, aprobación y devolución: política <c>RequiereDireccion2FA</c> (RN-12, CA-28.5).
/// <c>puede-publicar-ciclos</c>: <c>RequiereUsuarioInterno2FA</c> (Coordinador o Dirección), para la HU-03 del Área 1.
/// </summary>
[ApiController]
[Route("api/programas")]
[Produces("application/json")]
public class AprobacionDeProgramasController : ControllerBase
{
    private readonly ISender _sender;

    public AprobacionDeProgramasController(ISender sender) => _sender = sender;

    /// <summary>Bandeja "Programas pendientes de aprobación", del envío más antiguo al más reciente.</summary>
    [HttpGet("pendientes-de-aprobacion")]
    [Authorize(Policy = "RequiereDireccion2FA")]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramaPendienteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ProgramaPendienteDto>>> Pendientes(CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerProgramasPendientesDeAprobacionQuery(), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Resumen completo del programa, con la versión que la Dirección está revisando.</summary>
    [HttpGet("{id:guid}/resumen-de-revision")]
    [Authorize(Policy = "RequiereDireccion2FA")]
    [ProducesResponseType(typeof(ResumenDeRevisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResumenDeRevisionDto>> Resumen(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerResumenDeRevisionQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>CA-28.1: aprueba el programa Pendiente de aprobación → Vigente.</summary>
    [HttpPost("{id:guid}/aprobacion")]
    [Authorize(Policy = "RequiereDireccion2FA")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Aprobar(Guid id, [FromBody] AprobacionRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new AprobarProgramaCommand(id, request.VersionRevisada, request.Comentario), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    /// <summary>CA-28.2: devuelve el programa con observaciones obligatorias → En configuración.</summary>
    [HttpPost("{id:guid}/devolucion")]
    [Authorize(Policy = "RequiereDireccion2FA")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Devolver(Guid id, [FromBody] DevolucionRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new DevolverProgramaCommand(id, request.VersionRevisada, request.Observaciones), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    /// <summary>CA-28.4: ¿el programa admite ciclos de postulación? (solo si está Vigente). Lo consulta la HU-03.</summary>
    [HttpGet("{id:guid}/puede-publicar-ciclos")]
    [Authorize(Policy = "RequiereUsuarioInterno2FA")]
    [ProducesResponseType(typeof(PuedePublicarCiclosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PuedePublicarCiclosDto>> PuedePublicarCiclos(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ConsultarSiPuedePublicarCiclosQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

/// <summary>Cuerpo de la aprobación: la versión revisada y un comentario opcional. No incluye el estado destino.</summary>
public sealed record AprobacionRequest(int VersionRevisada, string? Comentario);

/// <summary>Cuerpo de la devolución: la versión revisada y las observaciones obligatorias.</summary>
public sealed record DevolucionRequest(int VersionRevisada, string? Observaciones);
