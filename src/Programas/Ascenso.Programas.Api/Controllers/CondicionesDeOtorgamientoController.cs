using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Programas.Presupuesto;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[Route("api/programas/{programaId:guid}/ciclos/{cicloId:guid}/condiciones-de-otorgamiento")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]
public sealed class CondicionesDeOtorgamientoController(ISender sender) : ControllerBase
{
    public sealed record Solicitud(IReadOnlyList<Guid>? PostulacionIds);

    [HttpPost]
    public async Task<ActionResult<CondicionesDeOtorgamientoDto>> Consultar(
        Guid programaId, Guid cicloId, Solicitud solicitud, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarCondicionesDeOtorgamiento(programaId, cicloId, solicitud.PostulacionIds), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}
