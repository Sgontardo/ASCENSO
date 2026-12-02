using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Application.Convocatorias;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None, VaryByHeader = "Authorization")]
public sealed class ConvocatoriasController(ISender sender) : ControllerBase
{
    [HttpGet("convocatorias")]
    public async Task<IActionResult> Listar(CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ListarConvocatoriasQuery(), ct));

    [HttpGet("convocatorias/{id:guid}")]
    public async Task<IActionResult> Detalle(Guid id, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new DetalleConvocatoriaQuery(id), ct));
}
