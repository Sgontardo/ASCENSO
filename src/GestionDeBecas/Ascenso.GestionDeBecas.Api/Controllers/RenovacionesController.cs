using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.Consultas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Route("api/seguimiento/becas/{becaId:guid}/renovaciones")]
[Authorize(Roles = "Becario")]
public sealed class RenovacionesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener(Guid becaId, CancellationToken ct)
    {
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sujeto, out var titular) || titular == Guid.Empty)
            return Forbid();

        return ResultadoHttp.De(await sender.Send(new ObtenerRenovacionesDelTitular(becaId, titular), ct));
    }
}
