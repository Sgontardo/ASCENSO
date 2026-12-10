using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Ofertas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>HU-34: bandeja de postulaciones seleccionadas y emisión de ofertas con su carta.</summary>
[ApiController]
[Route("api/programas/{id:guid}")]
[Produces("application/json")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioInterno)]
public class OfertasController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IServiceScopeFactory _alcances;

    public OfertasController(ISender sender, IServiceScopeFactory alcances)
    {
        _sender = sender;
        _alcances = alcances;
    }

    /// <summary>Paso 1: postulaciones seleccionadas o propuestas que todavía no tienen oferta.</summary>
    [HttpGet("postulaciones-seleccionadas")]
    [ProducesResponseType(typeof(IReadOnlyList<PostulacionSeleccionada>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<PostulacionSeleccionada>>> Seleccionadas(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new PostulacionesSeleccionadasQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>
    /// Pasos 1–8 y FA-6: emite una oferta por cada postulación, cada una en su propio alcance y transacción; un rechazo
    /// no detiene las demás. Devuelve cuántas se emitieron y cuáles no, con su motivo.
    /// </summary>
    [HttpPost("ofertas")]
    [EscrituraDeOtorgamiento]
    [ProducesResponseType(typeof(ResultadoDeEmisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Emitir(Guid id, [FromBody] EmitirOfertasRequest request, CancellationToken ct)
    {
        var postulaciones = request.PostulacionIds?.Distinct().ToList() ?? [];
        if (postulaciones.Count == 0)
            return Problem(title: "Validacion.Error", detail: "Indique al menos una postulación.", statusCode: StatusCodes.Status400BadRequest);

        var emitidas = new List<EmisionDeOfertaDto>();
        var noEmitidas = new List<OfertaNoEmitidaDto>();
        foreach (var postulacion in postulaciones)
        {
            await using var alcance = _alcances.CreateAsyncScope();
            var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new EmitirOfertaCommand(id, postulacion), ct);
            if (resultado.EsFallo)
                noEmitidas.Add(new OfertaNoEmitidaDto(postulacion, resultado.Error.Codigo, resultado.Error.Descripcion, null));
            else if (resultado.Valor.Emitida)
                emitidas.Add(resultado.Valor);
            else
                noEmitidas.Add(new OfertaNoEmitidaDto(postulacion, resultado.Valor.Motivo!, null, resultado.Valor.Disponible));
        }

        return Ok(new ResultadoDeEmisionDto(emitidas.Count, emitidas, noEmitidas));
    }
}

public sealed record EmitirOfertasRequest(IReadOnlyList<Guid>? PostulacionIds);

public sealed record OfertaNoEmitidaDto(Guid PostulacionId, string Motivo, string? Detalle, decimal? Disponible);

public sealed record ResultadoDeEmisionDto(int TotalEmitidas, IReadOnlyList<EmisionDeOfertaDto> Emitidas, IReadOnlyList<OfertaNoEmitidaDto> NoEmitidas);
