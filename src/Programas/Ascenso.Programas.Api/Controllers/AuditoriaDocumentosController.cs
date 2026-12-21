using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Auditoria;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// Endpoint estándar de documentos de auditoría (§7.1 y §7.2): CartaDeOtorgamiento (becaId) y
/// ConvenioConUniversidad (convenioId) como PDF. Protegido con JWT M2M de rol Integracion y azp configurado.
/// </summary>
[ApiController]
[Route("internos/auditoria/documentos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]
[ApiExplorerSettings(IgnoreApi = true)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public sealed class AuditoriaDocumentosController(ISender sender) : ControllerBase
{
    [HttpGet("{documentoId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid documentoId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ObtenerDocumentoDeAuditoriaQuery(documentoId), ct);
        if (resultado.EsFallo)
            return resultado.ToProblemDetails();

        var documento = resultado.Valor;
        return File(documento.Contenido, documento.TipoDeContenido, documento.NombreDeArchivo);
    }
}
