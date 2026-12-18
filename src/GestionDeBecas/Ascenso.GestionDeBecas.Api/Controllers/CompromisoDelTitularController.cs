using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Route("api/seguimiento/becas/{becaId:guid}/compromiso")]
public sealed class CompromisoDelTitularController(ConsultasDeOtorgamiento consultas, EmisionDeEnsayo otorgamiento, IConfiguration configuracion) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Becario")]
    public async Task<IActionResult> Obtener(Guid becaId, CancellationToken ct)
    {
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sujeto, out var titular) || titular == Guid.Empty) return Forbid();
        var compromiso = await consultas.CompromisoAsync(becaId, titular, ct);
        return compromiso is null ? NotFound() : Ok(compromiso);
    }

    [HttpPost("versiones")]
    [Authorize(Roles = "Becario")]
    [RequestSizeLimit(EmisionDeEnsayo.TamanoMaximoDeCompromiso + 65536)]
    public async Task<IActionResult> Cargar(Guid becaId, IFormFile archivo, CancellationToken ct)
    {
        if (!EmisionDeEnsayo.EscritorHabilitado(configuracion))
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sujeto, out var titular) || titular == Guid.Empty) return Forbid();
        if (archivo.Length is 0 or > EmisionDeEnsayo.TamanoMaximoDeCompromiso) return BadRequest();

        using var contenido = new MemoryStream();
        await archivo.CopyToAsync(contenido, ct);
        var respuesta = await otorgamiento.CargarCompromisoAsync(becaId, titular, contenido.ToArray(), archivo.ContentType, ct);
        return respuesta.Numero is { } numero ? Ok(new { numeroDeVersion = numero }) : StatusCode((int)respuesta.Estado);
    }

    [HttpPost("~/api/seguimiento/compromisos/{id:guid}/aprobacion")]
    [Authorize(Roles = "Coordinador")]
    public async Task<IActionResult> Aprobar(Guid id, CancellationToken ct)
    {
        if (!EmisionDeEnsayo.EscritorHabilitado(configuracion))
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!ConfiguracionDeSeguridad.TieneSegundoFactor(User) || !Guid.TryParse(sujeto, out var coordinador) || coordinador == Guid.Empty)
            return Forbid();
        return StatusCode((int)await otorgamiento.AprobarCompromisoAsync(id, coordinador, ct));
    }
    [HttpGet("documento")]
    [Authorize(Roles = "Becario")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Documento(Guid becaId, CancellationToken ct)
    {
        if (!Sujeto(out var titular)) return Forbid();
        var pdf = await otorgamiento.DocumentoDeCompromisoAsync(becaId, titular, ct);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", $"compromiso-{becaId}.pdf");
    }

    [HttpGet("~/api/seguimiento/compromisos/por-revisar")]
    [Authorize(Roles = "Coordinador")]
    public async Task<IActionResult> Bandeja(CancellationToken ct)
    {
        if (!Sujeto(out var coordinador) || !ConfiguracionDeSeguridad.TieneSegundoFactor(User)) return Forbid();
        return Ok(await otorgamiento.ListarCompromisosPorRevisarAsync(coordinador, ct));
    }

    [HttpGet("~/api/seguimiento/compromisos/{id:guid}/versiones/{numero:int}/archivo")]
    [Authorize(Roles = "Coordinador")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Archivo(Guid id, int numero, CancellationToken ct)
    {
        if (!Sujeto(out var coordinador) || !ConfiguracionDeSeguridad.TieneSegundoFactor(User)) return Forbid();
        var archivo = await otorgamiento.DescargarParaRevisionAsync(id, numero, coordinador, ct);
        return archivo is { } a ? File(a.Contenido, a.Mime, a.Nombre) : NotFound();
    }

    [HttpPost("~/api/seguimiento/compromisos/{id:guid}/rechazo")]
    [Authorize(Roles = "Coordinador")]
    public async Task<IActionResult> Rechazar(Guid id, SolicitudDeRechazo solicitud, CancellationToken ct)
    {
        if (!EmisionDeEnsayo.EscritorHabilitado(configuracion))
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (!Sujeto(out var coordinador) || !ConfiguracionDeSeguridad.TieneSegundoFactor(User)) return Forbid();
        return StatusCode((int)await otorgamiento.RechazarCompromisoAsync(id, coordinador, solicitud.Motivo, ct));
    }

    public sealed record SolicitudDeRechazo(string? Motivo);

    private bool Sujeto(out Guid id) =>
        Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id != Guid.Empty;
    [HttpGet("habilita-desembolsos")]
    [Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
    public async Task<IActionResult> HabilitaDesembolsos(Guid becaId, CancellationToken ct)
    {
        var habilitacion = await consultas.HabilitacionAsync(becaId, ct);
        return habilitacion is null ? NotFound() : Ok(habilitacion);
    }
}
