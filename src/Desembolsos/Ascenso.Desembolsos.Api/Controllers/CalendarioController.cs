using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

/// <summary>Programación del calendario de desembolsos (HU-42). Solo Administrador financiero con 2FA.</summary>
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/desembolsos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
public sealed class CalendarioController : ControllerBase
{
    private readonly ISender _sender;

    public CalendarioController(ISender sender) => _sender = sender;

    [HttpGet("becas-por-programar")]
    [ProducesResponseType(typeof(IReadOnlyList<BecaPorProgramarDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> BecasPorProgramar([FromQuery] string? periodo, CancellationToken ct) =>
        (await _sender.Send(new ObtenerBecasPorProgramar(periodo), ct)).ARespuesta();

    [HttpPost("becas/{becaId:guid}/calendario/propuesta")]
    [ProducesResponseType(typeof(PropuestaDeCalendarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Proponer(
        Guid becaId, [FromBody] PropuestaDeCalendarioHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AConsulta(becaId), ct)).ARespuesta();
    }

    [HttpPost("becas/{becaId:guid}/calendario")]
    [ProducesResponseType(typeof(CalendarioDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Programar(
        Guid becaId, [FromBody] ProgramarCalendarioHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        var resultado = await _sender.Send(cuerpo.AComando(becaId), ct);
        return resultado.EsExito
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : ResultadoHttp.Problema(resultado.Error);
    }

    [HttpPost("becas/{becaId:guid}/calendario/desembolsos")]
    [ProducesResponseType(typeof(CalendarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AgregarDesembolso(
        Guid becaId, [FromBody] DesembolsoSolicitado? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(new AgregarDesembolsoAlCalendario(becaId, cuerpo), ct)).ARespuesta();
    }
}
