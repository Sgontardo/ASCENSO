using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Compromisos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>HU-37: el becario consulta, descarga y carga su compromiso; el Área 4 consulta si habilita desembolsos.</summary>
[ApiController]
[Route("api/programas/becas/{becaId:guid}/compromiso")]
[Produces("application/json")]
public class CompromisoDelBecarioController : ControllerBase
{
    private readonly ISender _sender;

    public CompromisoDelBecarioController(ISender sender) => _sender = sender;

    /// <summary>Paso 1 y FA-2: estado, fecha límite, motivo del último rechazo y versiones.</summary>
    [HttpGet]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
    [ProducesResponseType(typeof(MiCompromisoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MiCompromisoDto>> Obtener(Guid becaId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new MiCompromisoQuery(becaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Paso 2: documento del compromiso en PDF para firmar.</summary>
    [HttpGet("documento")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
    [Produces("application/pdf", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Documento(Guid becaId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new DocumentoDelCompromisoQuery(becaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : File(resultado.Valor, "application/pdf", $"compromiso-{becaId}.pdf");
    }

    /// <summary>Pasos 3–5: carga el compromiso firmado (PDF, JPG o PNG, hasta 10 MB).</summary>
    [HttpPost("versiones")]
    [EscrituraDeOtorgamiento]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType(typeof(CargaDelCompromisoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Cargar(Guid becaId, IFormFile? archivo, CancellationToken ct)
    {
        byte[] contenido = [];
        if (archivo is not null)
        {
            using var memoria = new MemoryStream();
            await archivo.CopyToAsync(memoria, ct);
            contenido = memoria.ToArray();
        }

        var resultado = await _sender.Send(new CargarCompromisoCommand(becaId, contenido, archivo?.ContentType ?? string.Empty), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : CreatedAtAction(nameof(Obtener), new { becaId }, resultado.Valor);
    }

    /// <summary>RN-17 (CA-37.3): ¿la beca habilita desembolsos? Para el Área 4, Finanzas y la Dirección.</summary>
    [HttpGet("habilita-desembolsos")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDesembolsos)]
    [ProducesResponseType(typeof(HabilitaDesembolsosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HabilitaDesembolsosDto>> HabilitaDesembolsos(Guid becaId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new HabilitaDesembolsosQuery(becaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}
