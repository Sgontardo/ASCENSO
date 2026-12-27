using System.Text.Json;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = "Becario")]
[Route("api/seguimiento/mi-beca/reportes")]
public sealed class ReportesAcademicosController(ISender sender) : ControllerBase
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpGet("{periodo}")]
    [ProducesResponseType<Formulario>(200)]
    public async Task<IActionResult> Consultar(string periodo, [FromQuery] Guid? becaId, CancellationToken ct) =>
        ResultadoHttp.De(await sender.Send(new ObtenerFormulario(periodo, becaId), ct));

    public record Solicitud(string Periodo,
        [property:System.ComponentModel.Description("JSON con promedio, aprobadas, reprobadas, matricula y valores (diccionario nombre exacto a texto). Para certificados solo los campos pendientes. Adjuntar archivos de condiciones por su nombre.")]
        string Datos, Guid? BecaId, IFormFile? Notas, IFormFile? Inscripcion);
    const long LimiteTotalSolicitudBytes = 52_428_800; // 50 MiB
    const int MaximoArchivosPorEntrega = 10;

    [HttpPost, Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteTotalSolicitudBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteTotalSolicitudBytes)]
    [ProducesResponseType<Acuse>(201)]
    public Task<IActionResult> Entregar([FromForm] Solicitud solicitud, CancellationToken ct) => Guardar(solicitud, null, ct);

    [HttpPut("{reporteId:guid}"), Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteTotalSolicitudBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteTotalSolicitudBytes)]
    [ProducesResponseType<Acuse>(200)]
    public Task<IActionResult> Corregir(Guid reporteId, [FromForm] Solicitud solicitud, CancellationToken ct) => Guardar(solicitud, reporteId, ct);

    async Task<IActionResult> Guardar(Solicitud solicitud, Guid? reporteId, CancellationToken ct)
    {
        DatosAcademicos? datos;
        try { datos = JsonSerializer.Deserialize<DatosAcademicos>(solicitud.Datos, Json); }
        catch (JsonException ex) { return Problem(statusCode: 400, detail: $"Formato inválido en datos {ex.Path}."); }
        if (datos == null) return BadRequest();
        if (Request.Form.Files.Count > MaximoArchivosPorEntrega)
            return Problem(statusCode: 400, detail: $"Máximo {MaximoArchivosPorEntrega} archivos por entrega.");
        var archivos = new List<Constancia>();
        foreach (var f in Request.Form.Files)
        {
            if (f.Length > 10485760) return Problem(statusCode: 400, detail: "Máximo 10 MiB por archivo.");
            using var buffer = new MemoryStream();
            await f.CopyToAsync(buffer, ct);
            // Solo los dos campos fijos admiten variantes de mayúsculas.
            var campo = f.Name.Equals("notas", StringComparison.OrdinalIgnoreCase) ? "notas"
                : f.Name.Equals("inscripcion", StringComparison.OrdinalIgnoreCase) ? "inscripcion"
                : f.Name;
            archivos.Add(new(campo, f.FileName, f.ContentType, buffer.ToArray()));
        }
        try
        {
            var r = await sender.Send(new EntregarReporteAcademico(solicitud.Periodo, solicitud.BecaId,
                datos with { Valores = datos.Valores ?? new() }, archivos.ToArray(), reporteId), ct);
            if (r.EsExito && reporteId == null) return StatusCode(201, r.Valor);
            return ResultadoHttp.De(r);
        }
        catch (DbUpdateConcurrencyException) { return Problem(statusCode: 409, detail: "La versión del reporte cambió."); }
        catch (DbUpdateException) { return Problem(statusCode: 503, detail: "No se pudo confirmar el reporte y su bitácora."); }
        catch (IOException) { return Problem(statusCode: 503, detail: "Almacenamiento no disponible."); }
    }
}
