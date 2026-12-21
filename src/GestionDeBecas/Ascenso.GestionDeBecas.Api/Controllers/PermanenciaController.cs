using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = "Becario")]
[Route("api/seguimiento/mi-beca/permanencia")]
public sealed class PermanenciaController(ISender sender) : ControllerBase
{
    [HttpGet("{periodo}")]
    [ProducesResponseType<MiPermanencia>(200)]
    public async Task<IActionResult> Consultar(string periodo, [FromQuery] Guid? becaId, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new ObtenerMiPermanencia(periodo, becaId), ct));
}
