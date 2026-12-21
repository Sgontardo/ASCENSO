using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Ascenso.GestionDeBecas.Api.Seguridad;
using Microsoft.AspNetCore.RateLimiting;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/seguimiento/becas/{becaId:guid}/revocar")]
[Authorize(Policy = "RevocarBeca")]
public sealed class RevocacionDeBecasController(ISender sender) : ControllerBase
{
    public sealed record SolicitudDeRevocacion(string? Causa, string? Motivo);
    public sealed record ConfirmacionDeRevocacion(string? Causa, string? Motivo, string? CodigoOtp);
    private Guid Actor => Guid.Parse((User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier))!);

    [HttpPost("otp")]
    [EnableRateLimiting(ConfiguracionDeRateLimiting.Solicitud)]
    public async Task<IActionResult> Emitir(Guid becaId, SolicitudDeRevocacion datos, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new SolicitarOtpDeRevocacion(becaId, Actor, datos.Causa, datos.Motivo), ct));

    [HttpPost]
    public async Task<IActionResult> Revocar(Guid becaId, ConfirmacionDeRevocacion datos, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new RevocarBeca(becaId, Actor, datos.Causa, datos.Motivo, datos.CodigoOtp), ct));
}
