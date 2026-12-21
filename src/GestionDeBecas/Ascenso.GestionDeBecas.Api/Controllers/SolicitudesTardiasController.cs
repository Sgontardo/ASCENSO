using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.Conclusion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/seguimiento/becas/{becaId:guid}/solicitud-tardia")]
public sealed class SolicitudesTardiasController(ISender sender) : ControllerBase
{
    public sealed record Solicitud(DateTimeOffset Plazo, string Justificacion);

    [HttpPost]
    [Authorize(Policy = "AutorizarSolicitudTardia")]
    public async Task<IActionResult> Autorizar(Guid becaId, Solicitud datos, CancellationToken ct)
    {
        var actor = Guid.Parse((User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier))!);
        return ResultadoHttp.De(await sender.Send(new AutorizarSolicitudTardia(becaId, actor, datos.Plazo, datos.Justificacion), ct));
    }
}
