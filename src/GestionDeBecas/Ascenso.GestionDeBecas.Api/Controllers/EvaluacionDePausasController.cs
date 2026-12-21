using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.Pausas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Authorize(Policy = "EvaluarPausas")]
[Route("api/seguimiento/pausas")]
public sealed class EvaluacionDePausasController(ISender sender) : ControllerBase
{
    public record Rechazo(string? Motivo);

    [HttpGet]
    public async Task<IActionResult> Bandeja(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return ResultadoHttp.De(await sender.Send(new ObtenerPausasPorEvaluar(), ct));
    }

    [HttpGet("{id:guid}/justificante")]
    public async Task<IActionResult> Justificante(Guid id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var r = await sender.Send(new ObtenerJustificante(id), ct);
        if (r.EsFallo) return ResultadoHttp.De(r);
        return File(r.Valor.Bytes, r.Valor.Mime, r.Valor.Nombre);
    }

    [HttpPost("{id:guid}/aprobar")]
    public async Task<IActionResult> Aprobar(Guid id, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new AprobarPausa(id), ct));

    [HttpPost("{id:guid}/rechazar")]
    public async Task<IActionResult> Rechazar(Guid id, [FromBody] Rechazo? cuerpo, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new RechazarPausa(id, cuerpo?.Motivo), ct));
}
