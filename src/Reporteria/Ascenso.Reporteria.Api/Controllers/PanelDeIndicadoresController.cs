using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Indicadores;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Panel de indicadores (HU-80): postulantes activos por ciclo, tasa de aprobación, presupuesto ejecutado vs.
/// disponible y becarios en riesgo, del periodo actual o del elegido. Permiso <c>VerPanelDeIndicadores</c> del Área 7
/// y verificación en dos pasos; un Coordinador recibe 403 (FA-4). Los cambios llegan por <c>/hubs/indicadores</c>.
/// </summary>
[ApiController]
[Route("api/reporteria/panel-de-indicadores")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
[Produces("application/json")]
public sealed class PanelDeIndicadoresController : ControllerBase
{
    private readonly ISender _mediador;

    public PanelDeIndicadoresController(ISender mediador) => _mediador = mediador;

    /// <summary><c>periodo</c> AAAA-N (vacío = el actual), <c>programaId</c> y <c>universidadId</c>.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PanelDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Consultar([FromQuery] ConsultaDelPanel consulta, CancellationToken ct) =>
        (await _mediador.Send(new ConsultarPanelDeIndicadores(consulta), ct)).ARespuesta();

    /// <summary>La lista que compone un indicador: postulantes-activos, tasa-de-aprobacion, presupuesto o becarios-en-riesgo (FA-1).</summary>
    [HttpGet("{indicador}")]
    [ProducesResponseType(typeof(DetalleDeIndicadorDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Detalle(string indicador, [FromQuery] ConsultaDelPanel consulta, CancellationToken ct) =>
        (await _mediador.Send(new VerDetalleDeIndicador(indicador, consulta), ct)).ARespuesta();
}
