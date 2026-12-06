using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Domain.Conflictos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Conflictos de interés (HU-79, RF-39): registro único para toda la plataforma. No hay PUT ni DELETE sobre un
/// conflicto porque es irreversible (CA-79.3).
/// </summary>
[ApiController]
[Route("api/conflictos-de-interes")]
[Produces("application/json")]
public sealed class ConflictosDeInteresController : ControllerBase
{
    private const string PersonalQueDecide = ClaimsDeAscenso.RolCoordinador + "," + ClaimsDeAscenso.RolDireccion;

    private readonly ISender _sender;

    public ConflictosDeInteresController(ISender sender) => _sender = sender;

    /// <summary>
    /// ¿El usuario tiene un conflicto registrado con el postulante? <c>{ "tieneConflicto": true|false }</c>.
    /// Es el contrato que ya consume Evaluación (<c>AREA7_CONFLICTOS_URL</c>, HU-22). Anónimo por ahora porque ese
    /// cliente aún no envía token; solo responde un sí o un no sobre dos identificadores.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TieneConflictoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Consultar([FromQuery] Guid declaranteId, [FromQuery] Guid postulanteId, CancellationToken ct) =>
        (await _sender.Send(new ConsultarConflictoDeInteres(declaranteId, postulanteId), ct)).ARespuesta();

    /// <summary>
    /// Declara un conflicto con un postulante (pasos 3 a 5): causa, explicación y confirmación. Crea la reasignación
    /// pendiente para que la Dirección asigne un alterno. 422 <c>Conflictos.YaDeclarado</c> si ya existía (FA-4).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = PersonalQueDecide)]
    [ProducesResponseType(typeof(ConflictoDeclaradoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Declarar([FromBody] DeclaracionSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new DeclararConflictoDeInteres(
            solicitud.PostulanteId, solicitud.Causa, solicitud.Explicacion, solicitud.Confirmado, solicitud.OrigenId), ct)).ARespuesta();

    /// <summary>Conflictos que declaró el usuario actual.</summary>
    [HttpGet("mios")]
    [Authorize(Roles = PersonalQueDecide)]
    [ProducesResponseType(typeof(IReadOnlyList<ConflictoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Mios(CancellationToken ct) =>
        (await _sender.Send(new ListarMisConflictos(), ct)).ARespuesta();

    /// <summary>Bandeja de reasignaciones de la Dirección (sin la explicación del conflicto).</summary>
    [HttpGet("reasignaciones")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(typeof(IReadOnlyList<ResponsableAlternoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reasignaciones([FromQuery] EstadoDeReasignacion? estado, CancellationToken ct) =>
        (await _sender.Send(new ListarReasignaciones(estado), ct)).ARespuesta();

    /// <summary>
    /// Asigna el responsable alterno (paso 6, FA-2). 422 si el alterno no es válido; 503 si no se pudo consultar el
    /// directorio de usuarios.
    /// </summary>
    [HttpPut("reasignaciones/{id:guid}/alterno")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AsignarAlterno(Guid id, [FromBody] AlternoSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new AsignarResponsableAlterno(id, solicitud.AlternoId), ct)).ARespuesta();
}

public sealed record DeclaracionSolicitud(
    Guid PostulanteId, CausaDeConflicto? Causa, string? Explicacion, bool Confirmado, Guid? OrigenId);

public sealed record AlternoSolicitud(Guid AlternoId);
