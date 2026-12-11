using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Route("api/seguimiento/becas")]
[Authorize(Policy = "SuspenderBeca")]
public sealed class SuspensionDeBecasController(ISender sender) : ControllerBase
{
    public sealed record Solicitud(string? Motivo, string? AccionEsperada, DateOnly? FechaDeRevision, bool RevisionIndefinida);
    public sealed record Posposicion(DateOnly NuevaFecha, string? Justificacion);

    [HttpPost("{becaId:guid}/suspension/posponer-revision")]
    public async Task<IActionResult> Posponer(Guid becaId, Posposicion solicitud, CancellationToken ct)
    {
        var actor = Guid.Parse((User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier))!);
        return ResultadoHttp.De(await sender.Send(new PosponerRevisionDeSuspension(becaId, actor, solicitud.NuevaFecha,
            solicitud.Justificacion), ct));
    }

    [HttpPost("{becaId:guid}/suspender")]
    public async Task<IActionResult> Suspender(Guid becaId, Solicitud solicitud, CancellationToken ct)
    {
        var actor = Guid.Parse((User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier))!);
        return ResultadoHttp.De(await sender.Send(new SuspenderBeca(becaId, actor, solicitud.Motivo,
            solicitud.AccionEsperada, solicitud.FechaDeRevision, solicitud.RevisionIndefinida), ct));
    }
}
