using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Application.Consultas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

/// <summary>
/// Consultas de estado de la beca consumidas por Desembolsos (Área 4, design.md §6).
/// El estado se serializa siempre como texto (nunca numérico).
/// </summary>
[ApiController]
[Route("api/seguimiento/becas")]
[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
public sealed class BecasSeguimientoController(ISender sender) : ControllerBase
{
    [HttpGet("{becaId:guid}/estado-para-pagos")]
    public async Task<IActionResult> ObtenerEstadoParaPagos([FromRoute] Guid becaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ObtenerEstadoDeBecaParaPagos(becaId), ct);
        return ResultadoHttp.De(resultado);
    }

    [HttpGet("{becaId:guid}")]
    public async Task<IActionResult> ObtenerDetalle([FromRoute] Guid becaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ObtenerDetalleDeBeca(becaId), ct);
        return ResultadoHttp.De(resultado);
    }
}
