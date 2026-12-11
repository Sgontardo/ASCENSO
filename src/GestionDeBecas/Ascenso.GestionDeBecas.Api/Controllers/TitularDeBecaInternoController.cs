using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Route("internos/becas/{becaId:guid}/titular")]
[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class TitularDeBecaInternoController(IBecaRepository becas) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener(Guid becaId, CancellationToken ct)
    {
        if (becaId == Guid.Empty)
            return BadRequest();
        var beca = await becas.ObtenerPorIdAsync(new BecaId(becaId), ct);
        return beca is null ? NotFound() : Ok(new { personaId = beca.PersonaId.Valor, programaId = beca.ProgramaId.Valor });
    }
}
