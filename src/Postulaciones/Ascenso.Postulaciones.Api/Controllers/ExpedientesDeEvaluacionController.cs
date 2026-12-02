using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Documentos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
[Authorize(Policy = PoliticasDeAutorizacion.ExpedientesDeEvaluacion)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExpedientesDeEvaluacionController(IExpedientesDeEvaluacion expedientes) : ControllerBase
{
    [HttpGet("ciclos/{cicloId:guid}/postulaciones")]
    public async Task<IActionResult> Listar(Guid cicloId, [FromQuery] string? estado, CancellationToken ct)
    {
        if (estado != "EnEvaluacion") return BadRequest("El estado debe ser EnEvaluacion.");
        return Ok(await expedientes.ListarAsync(cicloId, ct));
    }

    [HttpGet("postulaciones/{id:guid}/expediente")]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        return ResultadoHttp.AActionResult(await expedientes.ObtenerAsync(id, ct), expediente =>
            Ok(expediente with
            {
                Documentos = expediente.Documentos.Select(d => d.Enlace.StartsWith("/descargas-documentales/", StringComparison.Ordinal)
                    ? d with { Enlace = $"{Request.Scheme}://{Request.Host}{Request.PathBase}{d.Enlace}" } : d).ToArray()
            }));
    }
}
