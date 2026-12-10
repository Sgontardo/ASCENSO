using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Compromisos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>HU-38: el Coordinador revisa los compromisos firmados de sus becarios.</summary>
[ApiController]
[Route("api/programas/compromisos")]
[Produces("application/json")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinador)]
public class RevisionDeCompromisosController : ControllerBase
{
    private readonly ISender _sender;

    public RevisionDeCompromisosController(ISender sender) => _sender = sender;

    /// <summary>Pasos 1–2: compromisos En revisión de sus programas (sin becarios con conflicto declarado).</summary>
    [HttpGet("por-revisar")]
    [ProducesResponseType(typeof(IReadOnlyList<CompromisoPorRevisarDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CompromisoPorRevisarDto>>> PorRevisar(CancellationToken ct)
    {
        var resultado = await _sender.Send(new CompromisosPorRevisarQuery(), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    [HttpGet("{id:guid}/versiones/{numero:int:min(1)}/archivo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Archivo(Guid id, int numero, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ArchivoParaRevisionQuery(id, numero), ct);
        if (resultado.EsFallo) return resultado.ToProblemDetails();

        var archivo = resultado.Valor;
        return File(archivo.Contenido, archivo.TipoMime, archivo.Nombre);
    }

    /// <summary>Pasos 3–5: aprueba; el Área 5 activa la beca y se habilitan los desembolsos.</summary>
    [HttpPost("{id:guid}/aprobacion")]
    [EscrituraDeOtorgamiento]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Aprobar(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new AprobarCompromisoCommand(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    /// <summary>FA-1: rechaza con motivo obligatorio; los desembolsos siguen bloqueados.</summary>
    [HttpPost("{id:guid}/rechazo")]
    [EscrituraDeOtorgamiento]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Rechazar(Guid id, [FromBody] RechazarCompromisoRequest? request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new RechazarCompromisoCommand(id, request?.Motivo), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }
}

public sealed record RechazarCompromisoRequest(string? Motivo);
