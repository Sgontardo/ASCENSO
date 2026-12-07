using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Exportaciones;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Exportación para auditoría externa (HU-72): vista previa, solicitud (se genera en segundo plano), estado, descarga
/// mientras el enlace esté vigente y regeneración. Solo el Administrador financiero y la Dirección (permiso
/// <c>ExportarParaAuditoria</c> del Área 7) con verificación en dos pasos.
/// </summary>
[ApiController]
[Route("api/reporteria/auditoria/exportaciones")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
[Produces("application/json")]
public sealed class AuditoriaExternaController : ControllerBase
{
    private readonly ISender _mediador;

    public AuditoriaExternaController(ISender mediador) => _mediador = mediador;

    /// <summary>Qué incluirá el paquete y cuántos documentos, sin generarlo (paso 2).</summary>
    [HttpPost("vista-previa")]
    [ProducesResponseType(typeof(VistaPreviaDeAuditoriaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> VistaPrevia([FromBody] SolicitudDeAuditoria solicitud, CancellationToken ct) =>
        (await _mediador.Send(new EstimarPaqueteDeAuditoria(solicitud), ct)).ARespuesta();

    /// <summary>Confirma la exportación: responde de inmediato y el aviso llega cuando el paquete está listo.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ExportacionDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Solicitar([FromBody] SolicitudDeAuditoria solicitud, CancellationToken ct) =>
        Aceptada(await _mediador.Send(new SolicitarExportacionParaAuditoria(solicitud), ct));

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ExportacionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MisExportaciones(CancellationToken ct) =>
        (await _mediador.Send(new ListarMisExportacionesParaAuditoria(), ct)).ARespuesta();

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ExportacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct) =>
        (await _mediador.Send(new ObtenerExportacionParaAuditoria(id), ct)).ARespuesta();

    /// <summary>El ZIP; con el enlace vencido responde 410 y se puede regenerar.</summary>
    [HttpGet("{id:guid}/paquete")]
    [Produces("application/zip", "application/json")]
    public async Task<IActionResult> Descargar(Guid id, CancellationToken ct)
    {
        var paquete = await _mediador.Send(new DescargarPaqueteDeAuditoria(id), ct);
        return paquete.EsFallo ? ResultadoHttp.Problema(paquete.Error) : File(paquete.Valor.Contenido, "application/zip", paquete.Valor.Nombre);
    }

    /// <summary>Una exportación nueva con los mismos filtros (FA-4).</summary>
    [HttpPost("{id:guid}/regeneracion")]
    [ProducesResponseType(typeof(ExportacionDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Regenerar(Guid id, CancellationToken ct) =>
        Aceptada(await _mediador.Send(new RegenerarExportacionParaAuditoria(id), ct));

    private IActionResult Aceptada(Domain.Comun.Result<ExportacionDto> resultado) =>
        resultado.EsFallo
            ? ResultadoHttp.Problema(resultado.Error)
            : AcceptedAtAction(nameof(Obtener), new { id = resultado.Valor.Id }, resultado.Valor);
}
