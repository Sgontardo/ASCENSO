using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Auditoria;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Endpoint estándar de documentos de auditoría (Tarea 5.3, §7.1 y §7.2): entrega el acta del ranking emitido
/// (documentoId = cicloId) o la decisión de un caso límite resuelto (documentoId = casoLimiteId) como PDF.
/// Protegido con JWT M2M de rol Integracion y azp configurado (Reportería); sin datos sensibles (RD-25).
/// </summary>
[ApiController]
[Route("internos/auditoria/documentos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]
[ApiExplorerSettings(IgnoreApi = true)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public sealed class AuditoriaDocumentosController : ControllerBase
{
    private readonly ISender _sender;

    public AuditoriaDocumentosController(ISender sender) => _sender = sender;

    [HttpGet("{documentoId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid documentoId, CancellationToken ct)
    {
        if (documentoId == Guid.Empty)
            return Problem(
                detail: "Debe indicar el identificador del documento.",
                statusCode: StatusCodes.Status400BadRequest,
                title: "Validacion.Datos");

        var resultado = await _sender.Send(new ObtenerDocumentoDeAuditoria(documentoId), ct);
        if (resultado.EsFallo)
            return ResultadoHttp.Problema(resultado.Error);

        var documento = resultado.Valor;
        return File(documento.Contenido, documento.TipoDeContenido, documento.NombreDeArchivo);
    }
}
