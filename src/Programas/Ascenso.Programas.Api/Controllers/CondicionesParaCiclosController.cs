using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Programas.Configurar;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[Route("api/programas/{programaId:guid}/condiciones-para-ciclo")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]
public sealed class CondicionesParaCiclosController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CondicionesParaCicloDto>> Obtener(Guid programaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarCondicionesParaCiclo(programaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

[ApiController]
[Route("internos/programas/{programaId:guid}/responsable")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class ResponsableDeProgramaController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ResponsableDeProgramaDto>> Obtener(Guid programaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarResponsableDePrograma(programaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}
