using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Programas.Configurar;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// HU-27: configuración de elegibilidad, permanencia, renovación y plazos de un programa (design decisión 8).
/// Solo mapea HTTP ↔ MediatR. Tipo de usuario y 2FA: política <c>RequiereCoordinador2FA</c>;
/// ser el responsable del programa: <c>AlcanceDelProgramaBehavior</c> (CA-27.6).
/// </summary>
[ApiController]
[Route("api/programas/{id:guid}")]
[Produces("application/json")]
[Authorize(Policy = "RequiereCoordinador2FA")]
public class ConfiguracionDelProgramaController : ControllerBase
{
    private readonly ISender _sender;

    public ConfiguracionDelProgramaController(ISender sender) => _sender = sender;

    /// <summary>Universidades con convenio Vigente y las carreras de su convenio (CA-27.2, CA-27.3).</summary>
    [HttpGet("universidades-elegibles")]
    [ProducesResponseType(typeof(IReadOnlyList<UniversidadConConvenioVigente>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<UniversidadConConvenioVigente>>> UniversidadesElegibles(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerUniversidadesElegiblesQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Configuración actual del programa, su estado y lo que falta para enviarla.</summary>
    [HttpGet("configuracion")]
    [ProducesResponseType(typeof(ConfiguracionDelProgramaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConfiguracionDelProgramaDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerConfiguracionQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Guarda la configuración sin enviarla; no exige completitud (FA-1).</summary>
    [HttpPut("configuracion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Guardar(Guid id, [FromBody] ConfiguracionRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new GuardarConfiguracionDelProgramaCommand(
            id,
            request.Universidades ?? [],
            request.Condiciones ?? [],
            request.Renovacion,
            request.Plazos,
            request.TextoDelCompromiso), ct);

        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    /// <summary>Envía la configuración a aprobación de la Dirección (CA-27.1). 422 con la lista de faltantes si está incompleta.</summary>
    [HttpPost("configuracion/enviar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Enviar(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new EnviarConfiguracionAAprobacionCommand(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }
}

/// <summary>Cuerpo de <c>PUT configuracion</c>: no incluye el programa (va en la ruta) ni su estado.</summary>
public sealed record ConfiguracionRequest(
    IReadOnlyList<UniversidadElegibleDto>? Universidades,
    IReadOnlyList<CondicionDePermanenciaDto>? Condiciones,
    ReglasDeRenovacionDto? Renovacion,
    PlazosDelProgramaDto? Plazos,
    string? TextoDelCompromiso);
