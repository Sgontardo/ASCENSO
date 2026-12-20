using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/desembolsos/reportes/financiero")]
[Authorize(Policy = ClaimsDeAscenso.Reportes)]
[ProducesResponseType(403)]
[ProducesResponseType(503)]
public sealed class ReportesFinancierosController(ISender sender) : ControllerBase
{
    /// <summary>Genera el estado financiero. Todos los programas o varios periodos se procesan en segundo plano.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(RespuestaReporte), 200)]
    [ProducesResponseType(typeof(RespuestaReporte), 202)]
    [ProducesResponseType(400)]
    public Task<IActionResult> Generar([FromBody] Criterios? criterios, CancellationToken ct) =>
        criterios == null || !ModelState.IsValid ? Task.FromResult<IActionResult>(ResultadoHttp.Problema(Domain.Comun.Error.Validacion("Criterios de reporte inválidos."))) :
        Ejecutar(new GenerarReporteFinanciero(criterios), ct);

    /// <summary>Consulta el estado y las cifras del reporte propio.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(RespuestaReporte), 200)]
    public Task<IActionResult> Estado(Guid id, CancellationToken ct) => Ejecutar(new ConsultarReporte(id, false), ct);

    /// <summary>Obtiene el enlace de descarga privado durante un máximo de quince minutos.</summary>
    [HttpGet("{id:guid}/archivo")]
    [ProducesResponseType(typeof(RespuestaReporte), 200)]
    public Task<IActionResult> Archivo(Guid id, CancellationToken ct) => Ejecutar(new ConsultarReporte(id, true), ct);

    async Task<IActionResult> Ejecutar(SolicitudReporte solicitud, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var r = await sender.Send(solicitud, ct);
            return r.EsExito && r.Valor.Estado == "Generando reporte" ? r.ARespuestaAceptada() : r.ARespuesta();
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return Result.Fallo<RespuestaReporte>(GenerarReporteFinancieroHandler.Indisponible).ARespuesta();
        }
    }
}
