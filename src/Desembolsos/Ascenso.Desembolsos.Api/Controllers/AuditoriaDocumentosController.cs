using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application.Auditoria;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

/// <summary>
/// Tarea 5.3 (§7.1 y §7.2): vista de lectura para auditoría externa del ComprobanteDeDesembolso.
/// Solo JWT de servicio con rol Integracion (y azp autorizado cuando se configura).
/// </summary>
[ApiController]
[Route("internos/auditoria/documentos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class AuditoriaDocumentosController(ISender sender) : ControllerBase
{
    [HttpGet("{documentoId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Descargar(Guid documentoId, CancellationToken ct)
    {
        if (documentoId == Guid.Empty)
            return ResultadoHttp.Problema(new Error(
                "Validacion.DocumentoId", "El identificador del documento no es válido."));

        var resultado = await sender.Send(new ObtenerComprobanteDeAuditoria(documentoId), ct);
        if (resultado.EsFallo)
            return ResultadoHttp.Problema(resultado.Error);

        var archivo = resultado.Valor;
        return File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
    }
}
