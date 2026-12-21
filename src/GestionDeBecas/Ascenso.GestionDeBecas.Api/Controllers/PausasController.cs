using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = "Becario")]
[Route("api/seguimiento/mi-beca/pausas")]
public sealed class PausasController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener([FromQuery] Guid? becaId, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new ObtenerMisPausas(becaId), ct));

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Solicitar([FromQuery] Guid? becaId, [FromForm] string motivo,
        [FromForm] DateOnly inicio, [FromForm] DateOnly fin, IFormFile? justificante, CancellationToken ct)
    {
        if (justificante == null || Request.Form.Files.Count != 1 || justificante.Length == 0)
            return ResultadoHttp.De(Result.Fallo(Error.Validacion("Adjunte un único justificante PDF, JPEG o PNG de hasta 10 MiB.")));
        if (justificante.Length > 10 * 1024 * 1024) return StatusCode(413);
        using var bytes = new MemoryStream();
        await justificante.CopyToAsync(bytes, ct);
        var archivo = new Constancia("justificante", justificante.FileName, justificante.ContentType, bytes.ToArray());
        var resultado = await sender.Send(new SolicitarPausa(becaId, motivo, inicio, fin, archivo), ct);
        if (resultado.EsFallo) return ResultadoHttp.De(resultado);
        return CreatedAtAction(nameof(Obtener), new { becaId = resultado.Valor.BecaId }, resultado.Valor);
    }

    [HttpDelete("{solicitudId:guid}")]
    public async Task<IActionResult> Retirar(Guid solicitudId, [FromQuery] Guid? becaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new RetirarSolicitudDePausa(solicitudId, becaId), ct);
        return resultado.EsExito ? NoContent() : ResultadoHttp.De(resultado);
    }
}
