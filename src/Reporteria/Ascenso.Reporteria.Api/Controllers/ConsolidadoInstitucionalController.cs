using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Institucional;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Reportes › Consolidado institucional (HU-69): totales de todos los programas con filtros y agrupación, y su
/// exportación en CSV o PDF. Solo con el permiso <c>VerConsolidadoInstitucional</c> del Área 7 (la Dirección) y
/// verificación en dos pasos; un Coordinador o un Administrador financiero reciben 403.
/// </summary>
[ApiController]
[Route("api/reporteria/consolidado-institucional")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
[Produces("application/json")]
public sealed class ConsolidadoInstitucionalController : ControllerBase
{
    private readonly ISender _mediador;

    public ConsolidadoInstitucionalController(ISender mediador) => _mediador = mediador;

    /// <summary>
    /// <c>periodo</c> AAAA-N o <c>todos</c> (vacío = el actual), <c>programaId</c>, <c>universidadId</c>, <c>carreraId</c> y
    /// <c>agrupar</c> (periodo, programa, universidad o carrera).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ConsolidadoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Consultar([FromQuery] ConsultaDelConsolidado consulta, CancellationToken ct) =>
        (await _mediador.Send(new ConsultarConsolidadoInstitucional(consulta), ct)).ARespuesta();

    /// <summary>
    /// Exporta la vista: <c>{ periodo, programaId, universidadId, carreraId, agrupar, formato: csv|pdf }</c>. Lista al
    /// instante (200) o, si abarca todos los periodos y programas, en segundo plano (202) con aviso al terminar (FA-1).
    /// </summary>
    [HttpPost("exportaciones")]
    [ProducesResponseType(typeof(ExportacionDeReporteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ExportacionDeReporteDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Exportar([FromBody] SolicitudDeExportacionInstitucional cuerpo, CancellationToken ct)
    {
        var resultado = await _mediador.Send(new ExportarConsolidadoInstitucional(
            new ConsultaDelConsolidado(cuerpo.Periodo, cuerpo.ProgramaId, cuerpo.UniversidadId, cuerpo.CarreraId, cuerpo.Agrupar),
            cuerpo.Formato), ct);
        if (resultado.EsFallo) return ResultadoHttp.Problema(resultado.Error);
        return resultado.Valor.EnSegundoPlano ? Accepted(resultado.Valor) : Ok(resultado.Valor);
    }

    [HttpGet("exportaciones/{id:guid}")]
    [ProducesResponseType(typeof(ExportacionDeReporteDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Exportacion(Guid id, CancellationToken ct) =>
        (await _mediador.Send(new ObtenerExportacionDeReporte(id), ct)).ARespuesta();

    [HttpGet("exportaciones/{id:guid}/archivo")]
    [Produces("text/csv", "application/pdf", "application/json")]
    public async Task<IActionResult> Archivo(Guid id, CancellationToken ct)
    {
        var archivo = await _mediador.Send(new DescargarExportacionDeReporte(id), ct);
        return archivo.EsFallo
            ? ResultadoHttp.Problema(archivo.Error)
            : File(archivo.Valor.Contenido, archivo.Valor.TipoDeContenido, archivo.Valor.Nombre);
    }
}

public sealed record SolicitudDeExportacionInstitucional(
    string? Periodo, Guid? ProgramaId, Guid? UniversidadId, Guid? CarreraId, string? Agrupar, string? Formato);
