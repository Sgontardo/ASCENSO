using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Postulaciones;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
[Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PostulacionesController(ISender sender) : ControllerBase
{
    [HttpGet("mis-postulaciones")]
    public async Task<IActionResult> MisPostulaciones(CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new MisPostulacionesQuery(), ct));

    [HttpPost("ciclos/{cicloId:guid}/postulaciones")]
    public async Task<IActionResult> Iniciar(Guid cicloId, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new IniciarPostulacionCommand(cicloId), ct),
            p => CreatedAtAction(nameof(Obtener), new { id = p.Id }, p));

    [HttpGet("mis-postulaciones/{id:guid}")]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ObtenerMiPostulacionQuery(id), ct));

    [HttpPost("mis-postulaciones/{id:guid}/retiro")]
    public async Task<IActionResult> Retirar(Guid id, ConfirmacionDeRetiro solicitud, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new RetirarPostulacionCommand(id, solicitud.EstadoEsperado, solicitud.Motivo), ct));

    public sealed record ConfirmacionDeRetiro(string? EstadoEsperado, string? Motivo);

    [HttpPost("postulaciones/{id:guid}/envio")]
    public async Task<IActionResult> Enviar(Guid id, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new EnviarPostulacionCommand(id), ct));
}
