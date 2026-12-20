using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Application.Revisiones;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/desembolsos/alertas/revision-de-suspension")]
[Authorize(Policy = "AlertasDeRevisionDeSuspension")]
public sealed class AlertasDeRevisionController(ISender sender) : ControllerBase
{
    /// <summary>Consulta las alertas vigentes de los programas a cargo del coordinador con segundo factor.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AlertaDeRevisionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Obtener(CancellationToken ct)
    {
        var resultado = await sender.Send(new ObtenerAlertasDeRevisionDeSuspension(), ct);
        return resultado.EsExito ? Ok(resultado.Valor) : ResultadoHttp.Problema(resultado.Error);
    }
}
