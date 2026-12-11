using System.Security.Claims;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Authorize(Roles = "Postulante")]
[Route("api/seguimiento/ofertas/{ofertaId:guid}")]
public sealed class OfertasDelTitularController(ConsultasDeOtorgamiento consultas, EmisionDeEnsayo emision,
    IConfiguration configuracion) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener(Guid ofertaId, CancellationToken ct)
    {
        if (!ObtenerTitular(out var titular)) return Forbid();
        var oferta = await consultas.OfertaAsync(ofertaId, titular, ct);
        return oferta is null ? NotFound() : Ok(oferta);
    }

    [HttpPost("rechazo")]
    public async Task<IActionResult> Rechazar(Guid ofertaId, [FromBody] SolicitudDeRechazo? solicitud, CancellationToken ct)
    {
        if (!EmisionDeEnsayo.EscritorHabilitado(configuracion))
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Escritura de Otorgamiento deshabilitada");
        if (!ObtenerTitular(out var titular)) return Forbid();
        var motivo = solicitud?.Motivo?.Trim();
        if (motivo?.Length > 500) return BadRequest();
        if (await consultas.OfertaAsync(ofertaId, titular, ct) is null) return NotFound();

        try
        {
            var rechazo = await emision.RechazarAsync(ofertaId, titular, string.IsNullOrEmpty(motivo) ? null : motivo, ct);
            return rechazo is null ? Conflict() : Ok(new { rechazo.OfertaId, rechazo.MontoLiberado });
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private bool ObtenerTitular(out Guid titular) =>
        Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out titular)
            && titular != Guid.Empty;

    public sealed record SolicitudDeRechazo(string? Motivo);
}
