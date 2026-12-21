using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/seguimiento/becas")]
[Authorize(Policy = "DecidirConsecuencia")]
public sealed class ConsecuenciasController(ISender sender) : ControllerBase
{
    Guid Actor => Guid.Parse((User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier))!);

    [HttpGet("incumplimientos")]
    public async Task<IActionResult> Bandeja(CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new IncumplimientosPorDecidir(Actor), ct));

    [HttpPost("consecuencias/{id:guid}/otp")]
    [EnableRateLimiting(ConfiguracionDeRateLimiting.Solicitud)]
    public async Task<IActionResult> SolicitarOtpDeConsecuencia(Guid id, SolicitudDeConsecuencia solicitud, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new SolicitarOtpDeConsecuencia(solicitud.Datos(id, Actor)), ct));

    [HttpPost("consecuencias/{id:guid}/confirmar")]
    public async Task<IActionResult> ConfirmarConsecuencia(Guid id, SolicitudDeConsecuencia solicitud, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new ConfirmarConsecuencia(solicitud.Datos(id, Actor)), ct));

    [HttpPost("consecuencias/{id:guid}/ajustar")]
    public async Task<IActionResult> AjustarConsecuencia(Guid id, SolicitudDeConsecuencia solicitud, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new AjustarConsecuencia(solicitud.Datos(id, Actor)), ct));

    [HttpPost("consecuencias/{id:guid}/descartar")]
    public async Task<IActionResult> DescartarConsecuencia(Guid id, DescarteDeConsecuencia solicitud, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new DescartarConsecuencia(new(id, Actor, solicitud.Justificacion)), ct));
}
