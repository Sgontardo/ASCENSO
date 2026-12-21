using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/seguimiento")]
public sealed class LineaDeTiempoController(ISender sender) : ControllerBase
{
    private Guid Actor() =>
        Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;

    private static readonly string[] RolesInternos = ["Coordinador", "Direccion", "AdministradorFinanciero"];

    private string[] RolesFundacion() =>
        RolesInternos.Where(User.IsInRole).ToArray();

    [HttpGet("mi-beca")]
    [Authorize(Policy = "Becario")]
    public async Task<IActionResult> MisBecas(CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new MisBecas(Actor()), ct));

    [HttpGet("mi-beca/linea-de-tiempo")]
    [Authorize(Policy = "Becario")]
    public async Task<IActionResult> MiLineaDeTiempo(
        [FromQuery] Guid? becaId,
        [FromQuery] string? tipo,
        [FromQuery] string? periodo,
        CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new ConsultarHistoria(new(Actor(), "Becario"), becaId, tipo, periodo), ct));

    [HttpGet("mi-beca/linea-de-tiempo/{eventoId:guid}/documentos/{documentoId:guid}")]
    [Authorize(Policy = "Becario")]
    public async Task<IActionResult> MiDocumento(
        Guid eventoId,
        Guid documentoId,
        [FromQuery] Guid? becaId,
        CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var resultado = await sender.Send(new DocumentoDeHito(new(Actor(), "Becario"), becaId, eventoId, documentoId), ct);
        if (resultado.EsFallo) return ResultadoHttp.De(resultado);
        return File(resultado.Valor.Bytes, resultado.Valor.Mime, resultado.Valor.Nombre);
    }

    [HttpGet("becas/{becaId:guid}/linea-de-tiempo")]
    [Authorize(Policy = "ConsultarLineaDeTiempoFundacion")]
    public async Task<IActionResult> LineaDeTiempo(
        Guid becaId,
        [FromQuery] string? tipo,
        [FromQuery] string? periodo,
        CancellationToken ct)
    {
        var roles = RolesFundacion();
        if (roles.Length == 0) return ResultadoHttp.De(Result.Fallo(Error.AccesoDenegado));
        return ResultadoHttp.De(await sender.Send(new ConsultarHistoria(new(Actor(), roles[0], roles), becaId, tipo, periodo), ct));
    }

    [HttpGet("becas/{becaId:guid}/linea-de-tiempo/{eventoId:guid}/documentos/{documentoId:guid}")]
    [Authorize(Policy = "ConsultarLineaDeTiempoFundacion")]
    public async Task<IActionResult> Documento(
        Guid becaId,
        Guid eventoId,
        Guid documentoId,
        CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var roles = RolesFundacion();
        if (roles.Length == 0) return ResultadoHttp.De(Result.Fallo(Error.AccesoDenegado));
        var resultado = await sender.Send(new DocumentoDeHito(new(Actor(), roles[0], roles), becaId, eventoId, documentoId), ct);
        if (resultado.EsFallo) return ResultadoHttp.De(resultado);
        return File(resultado.Valor.Bytes, resultado.Valor.Mime, resultado.Valor.Nombre);
    }
}
