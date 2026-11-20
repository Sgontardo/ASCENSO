using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Comites.AgregarMiembros;
using Ascenso.Evaluacion.Application.Comites.Consultas;
using Ascenso.Evaluacion.Application.Comites.DesactivarMiembro;
using Ascenso.Evaluacion.Application.Comites.DesignarJefatura;
using Ascenso.Evaluacion.Application.Evaluaciones;
using Ascenso.Evaluacion.Application.Evaluaciones.Consultas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Comité evaluador de un programa (HU-14, RF-06). Solo el Coordinador del programa, con verificación en dos
/// pasos: el rol y el segundo factor los exige la política; el alcance por programa, el behavior
/// AlcanceDelPrograma (CA-14.5). Toda denegación responde 403 sin modificar nada.
/// </summary>
[ApiController]
[Route("api/evaluacion/programas/{programaId:guid}")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public sealed class ComiteEvaluadorController : ControllerBase
{
    private readonly ISender _sender;

    public ComiteEvaluadorController(ISender sender) => _sender = sender;

    /// <summary>Miembros del comité: nombre, tipo, activo o inactivo y jefatura (HU-14 paso 2).</summary>
    [HttpGet("comite")]
    [ProducesResponseType(typeof(ComiteDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ObtenerComite(Guid programaId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerComiteDelPrograma(programaId), ct)).ARespuesta();

    /// <summary>Usuarios con el rol de Miembro del comité evaluador que coinciden con el texto (paso 3, FA-2).</summary>
    [HttpGet("comite/candidatos")]
    [ProducesResponseType(typeof(CandidatosAlComiteDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> BuscarCandidatos(Guid programaId, [FromQuery] string? texto, CancellationToken ct) =>
        (await _sender.Send(new BuscarCandidatosAlComite(programaId, texto ?? string.Empty), ct)).ARespuesta();

    /// <summary>Agrega uno o varios miembros activos y les notifica su incorporación (pasos 4–5, CA-14.1, CA-14.2).</summary>
    [HttpPost("comite/miembros")]
    [ProducesResponseType(typeof(RespuestaDelComite), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AgregarMiembros(
        Guid programaId, [FromBody] AgregarMiembrosSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new AgregarMiembrosAlComite(programaId, solicitud.UsuarioIds ?? Array.Empty<Guid>()), ct))
        .ARespuesta();

    /// <summary>Desactiva a un miembro; sus evaluaciones pendientes se anulan para reasignarlas (FA-3, CA-14.4).</summary>
    [HttpPost("comite/miembros/{usuarioId:guid}/desactivacion")]
    [ProducesResponseType(typeof(RespuestaDelComite), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DesactivarMiembro(Guid programaId, Guid usuarioId, CancellationToken ct) =>
        (await _sender.Send(new DesactivarMiembroDelComite(programaId, usuarioId), ct)).ARespuesta();

    /// <summary>Designa la jefatura del comité; reemplaza a la anterior (paso 6, FA-4, CA-14.3).</summary>
    [HttpPut("comite/jefatura")]
    [ProducesResponseType(typeof(RespuestaDelComite), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DesignarJefatura(
        Guid programaId, [FromBody] DesignarJefaturaSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new DesignarJefaturaDelComite(programaId, solicitud.UsuarioId), ct)).ARespuesta();

    /// <summary>Evaluaciones anuladas cuyas postulaciones necesitan reasignación (alerta de FA-3).</summary>
    [HttpGet("evaluaciones/requieren-reasignacion")]
    [ProducesResponseType(typeof(IReadOnlyList<EvaluacionPorReasignarDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RequierenReasignacion(Guid programaId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerEvaluacionesQueRequierenReasignacion(programaId), ct)).ARespuesta();
}

public sealed record AgregarMiembrosSolicitud(IReadOnlyList<Guid>? UsuarioIds);

public sealed record DesignarJefaturaSolicitud(Guid UsuarioId);
