using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Bitacora;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Contrato D8 (HU-61): línea de tiempo consolidada de una beca para Gestión de Becas. Solo servicio a servicio
/// (rol Integracion/ServicioInterno); con <c>REPORTERIA_D8_CLIENT_ID</c> se exige además ese <c>azp</c>. No expone
/// datos, justificación, nombre del actor ni datos bancarios (RD-25).
/// </summary>
[ApiController]
[Route("internos/becas")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]
[ApiExplorerSettings(IgnoreApi = true)]
[Produces("application/json")]
public sealed class LineaDeTiempoInternaController : ControllerBase
{
    private readonly ISender _mediador;
    private readonly IConfiguration _configuracion;

    public LineaDeTiempoInternaController(ISender mediador, IConfiguration configuracion)
    {
        _mediador = mediador;
        _configuracion = configuracion;
    }

    [HttpGet("{becaId:guid}/linea-de-tiempo")]
    [ProducesResponseType(typeof(LineaDeTiempoDeBecaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Obtener(Guid becaId, CancellationToken ct)
    {
        if (ClienteNoAutorizado() is { } rechazo) return rechazo;
        return (await _mediador.Send(new ConsultarLineaDeTiempoDeBeca(becaId), ct)).ARespuesta();
    }

    private IActionResult? ClienteNoAutorizado()
    {
        var permitidos = _configuracion["REPORTERIA_D8_CLIENT_ID"];
        if (string.IsNullOrWhiteSpace(permitidos)) return null;
        var azp = User.FindFirst("azp")?.Value;
        if (permitidos.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(cliente => string.Equals(cliente, azp, StringComparison.OrdinalIgnoreCase)))
            return null;

        return new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Acceso.ClienteNoAutorizado",
            Detail = "El cliente no está autorizado para consultar la línea de tiempo."
        })
        {
            StatusCode = StatusCodes.Status403Forbidden,
            ContentTypes = { "application/problem+json" }
        };
    }
}
