using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Application.Periodos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

/// <summary>GET /internos/periodos/{codigo}/en-uso (CA-78.6, §8.1).</summary>
[ApiController]
[Route("internos/periodos")]
[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class PeriodosEnUsoController(ISender sender) : ControllerBase
{
    [HttpGet("{codigo}/en-uso")]
    public async Task<IActionResult> EnUso(string codigo, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new ConsultarUsoDePeriodoQuery(codigo), ct));
}
