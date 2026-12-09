using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Impacto;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Reporte de impacto para un donante (HU-68): generar (queda la vista previa con la fecha de corte), descargar el PDF,
/// enviarlo al contacto del donante y programar el envío al cierre de cada periodo. Permiso
/// <c>GenerarReporteDeImpacto</c> del Área 7 (por defecto la Dirección) con verificación en dos pasos. El enlace que
/// recibe el donante es la única ruta anónima.
/// </summary>
[ApiController]
[Route("api/reporteria/reportes-de-impacto")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
[Produces("application/json")]
public sealed class ReportesDeImpactoController : ControllerBase
{
    private readonly ISender _mediador;

    public ReportesDeImpactoController(ISender mediador) => _mediador = mediador;

    /// <summary>Genera el reporte (programas vacío = todos los que financia el donante en el periodo).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ReporteDeImpactoDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Generar([FromBody] SolicitudDeReporteDeImpacto cuerpo, CancellationToken ct)
    {
        var resultado = await _mediador.Send(new GenerarReporteDeImpacto(cuerpo.DonanteId, cuerpo.Programas, cuerpo.Periodo), ct);
        return resultado.EsFallo
            ? ResultadoHttp.Problema(resultado.Error)
            : CreatedAtAction(nameof(Obtener), new { id = resultado.Valor.Id }, resultado.Valor);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ReporteDeImpactoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromQuery] Guid? donanteId, CancellationToken ct) =>
        (await _mediador.Send(new ListarReportesDeImpacto(donanteId), ct)).ARespuesta();

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ReporteDeImpactoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct) =>
        (await _mediador.Send(new ObtenerReporteDeImpacto(id), ct)).ARespuesta();

    [HttpGet("{id:guid}/pdf")]
    [Produces("application/pdf", "application/json")]
    public async Task<IActionResult> Pdf(Guid id, CancellationToken ct) =>
        Archivo(await _mediador.Send(new DescargarReporteDeImpacto(id), ct));

    /// <summary>Exportar y enviar: sin correo válido queda para descargar y la respuesta trae el aviso (FA-4).</summary>
    [HttpPost("{id:guid}/envio")]
    [ProducesResponseType(typeof(ReporteDeImpactoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Enviar(Guid id, CancellationToken ct) =>
        (await _mediador.Send(new EnviarReporteDeImpacto(id), ct)).ARespuesta();

    /// <summary>El enlace del correo del donante (vence a los 30 días por defecto).</summary>
    [HttpGet("enlaces/{token}")]
    [AllowAnonymous]
    [Produces("application/pdf", "application/json")]
    public async Task<IActionResult> PorEnlace(string token, CancellationToken ct) =>
        Archivo(await _mediador.Send(new DescargarReporteDeImpactoPorEnlace(token), ct));

    [HttpPost("programaciones")]
    [ProducesResponseType(typeof(ProgramacionDeImpactoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Programar([FromBody] SolicitudDeProgramacion cuerpo, CancellationToken ct) =>
        (await _mediador.Send(new ProgramarReporteDeImpacto(cuerpo.DonanteId, cuerpo.Programas), ct)).ARespuesta();

    [HttpGet("programaciones")]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramacionDeImpactoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Programaciones([FromQuery] Guid? donanteId, CancellationToken ct) =>
        (await _mediador.Send(new ListarProgramacionesDeImpacto(donanteId), ct)).ARespuesta();

    [HttpDelete("programaciones/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancelar(Guid id, CancellationToken ct)
    {
        var resultado = await _mediador.Send(new CancelarProgramacionDeImpacto(id), ct);
        return resultado.EsFallo ? ResultadoHttp.Problema(resultado.Error) : NoContent();
    }

    private IActionResult Archivo(Domain.Comun.Result<PdfDeImpacto> pdf) =>
        pdf.EsFallo ? ResultadoHttp.Problema(pdf.Error) : File(pdf.Valor.Contenido, "application/pdf", pdf.Valor.Nombre);
}

public sealed record SolicitudDeReporteDeImpacto(Guid DonanteId, IReadOnlyList<Guid>? Programas, string? Periodo);

public sealed record SolicitudDeProgramacion(Guid DonanteId, IReadOnlyList<Guid>? Programas);
