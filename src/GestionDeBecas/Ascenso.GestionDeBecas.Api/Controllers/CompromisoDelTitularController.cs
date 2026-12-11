using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Route("api/seguimiento/becas/{becaId:guid}/compromiso")]
public sealed class CompromisoDelTitularController(ConsultasDeOtorgamiento consultas) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Becario")]
    public async Task<IActionResult> Obtener(Guid becaId, CancellationToken ct)
    {
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sujeto, out var titular) || titular == Guid.Empty) return Forbid();
        var compromiso = await consultas.CompromisoAsync(becaId, titular, ct);
        return compromiso is null ? NotFound() : Ok(compromiso);
    }

    [HttpGet("habilita-desembolsos")]
    [Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
    public async Task<IActionResult> HabilitaDesembolsos(Guid becaId, CancellationToken ct)
    {
        var habilitacion = await consultas.HabilitacionAsync(becaId, ct);
        return habilitacion is null ? NotFound() : Ok(habilitacion);
    }
}
