using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application.Calendario;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Calendario académico (HU-78, RF-38). Las consultas son el servicio abierto que usan todas las áreas
/// (Postulaciones y Desembolsos ya consumen <c>periodo-actual</c>, <c>periodos</c> y <c>periodos/por-codigo</c>):
/// son anónimas porque los periodos no son datos sensibles y esos clientes aún no envían token. Los cambios
/// exigen la Dirección con verificación en dos pasos.
/// </summary>
[ApiController]
[Route("api/calendario")]
[Produces("application/json")]
public sealed class CalendarioController : ControllerBase
{
    private readonly ISender _sender;

    public CalendarioController(ISender sender) => _sender = sender;

    /// <summary>Periodo actual: <c>{ id, codigo, fechaInicio, fechaFin, estado }</c>. 404 si todavía no hay uno.</summary>
    [HttpGet("periodo-actual")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PeriodoActual(CancellationToken ct) =>
        (await _sender.Send(new ObtenerPeriodoActual(), ct)).ARespuesta();

    /// <summary>Todos los periodos ordenados por inicio, incluidos los Anteriores (CA-78.5).</summary>
    [HttpGet("periodos")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<PeriodoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct) =>
        (await _sender.Send(new ListarPeriodos(desde, hasta), ct)).ARespuesta();

    [HttpGet("periodos/{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PorId(Guid id, CancellationToken ct) =>
        (await _sender.Send(new ObtenerPeriodoPorId(id), ct)).ARespuesta();

    [HttpGet("periodos/por-codigo/{codigo}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PorCodigo(string codigo, CancellationToken ct) =>
        (await _sender.Send(new ObtenerPeriodoPorCodigo(codigo), ct)).ARespuesta();

    /// <summary>Crea un periodo (CA-78.1): queda Futuro. 400 formato o fechas, 422 código repetido o solapamiento.</summary>
    [HttpPost("periodos")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(typeof(PeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Crear([FromBody] PeriodoSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new CrearPeriodoAcademico(solicitud.Codigo, solicitud.FechaInicio, solicitud.FechaFin), ct)).ARespuesta();

    /// <summary>Edita las fechas (FA-3): Futuro libremente, del Actual solo el fin; nunca un Anterior.</summary>
    [HttpPut("periodos/{codigo}")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(typeof(PeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Editar(string codigo, [FromBody] FechasSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new EditarPeriodoAcademico(codigo, solicitud.FechaInicio, solicitud.FechaFin), ct)).ARespuesta();

    /// <summary>Elimina un periodo Futuro sin nada ligado (FA-4, CA-78.6). 503 si no se pudo verificar el uso.</summary>
    [HttpDelete("periodos/{codigo}")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Eliminar(string codigo, CancellationToken ct) =>
        (await _sender.Send(new EliminarPeriodoAcademico(codigo), ct)).ARespuesta();

    /// <summary>Adelanta el periodo siguiente (FA-2) con justificación y confirmación.</summary>
    [HttpPost("periodos/{codigo}/activacion-anticipada")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(typeof(PeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ActivarAnticipadamente(
        string codigo, [FromBody] ActivacionAnticipadaSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new ActivarPeriodoAnticipadamente(codigo, solicitud.Justificacion, solicitud.Confirmado), ct)).ARespuesta();
}

public sealed record PeriodoSolicitud(string Codigo, DateOnly FechaInicio, DateOnly FechaFin);

public sealed record FechasSolicitud(DateOnly FechaInicio, DateOnly FechaFin);

public sealed record ActivacionAnticipadaSolicitud(string? Justificacion, bool Confirmado);
