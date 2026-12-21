using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Programas.Presupuesto;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// HU-32: presupuesto y cupo de los programas desde el modelo de lectura. Las cifras en vivo llegan por el servicio de
/// notificaciones con el evento <c>PresupuestoDelProgramaActualizado</c>.
/// </summary>
[ApiController]
[Route("api/programas")]
[Produces("application/json")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPresupuestoDelPrograma)]
public class PresupuestoDeProgramasController : ControllerBase
{
    private readonly ISender _sender;

    public PresupuestoDeProgramasController(ISender sender) => _sender = sender;

    /// <summary>Pasos 1–2: programas visibles para el rol (el Coordinador, solo los suyos; CA-32.5).</summary>
    [HttpGet("presupuesto")]
    [ProducesResponseType(typeof(IReadOnlyList<PresupuestoDeProgramaDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PresupuestoDeProgramaDto>>> Listar(CancellationToken ct)
    {
        var resultado = await _sender.Send(new PresupuestoDeProgramasQuery(), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Pasos 3–4: desglose del comprometido y aportes por donante (FA-3: 403 a otro Coordinador).</summary>
    [HttpGet("{id:guid}/presupuesto")]
    [ProducesResponseType(typeof(DetalleDelPresupuestoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DetalleDelPresupuestoDto>> Detalle(Guid id, [FromQuery] string? periodo,
        CancellationToken ct)
    {
        var resultado = await _sender.Send(new DetalleDelPresupuestoQuery(id, periodo), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}
