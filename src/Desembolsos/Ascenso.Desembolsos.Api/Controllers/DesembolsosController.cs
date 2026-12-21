using Microsoft.AspNetCore.RateLimiting;
using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

/// <summary>Gestión de desembolsos: confirmación con OTP (HU-43), fallas, devoluciones y reprogramación (HU-44). Solo Administrador financiero con 2FA (consulta de programados también admite Integracion para Área 5).</summary>
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/desembolsos")]
[Produces("application/json")]
public sealed class DesembolsosController : ControllerBase
{
    private readonly ISender _sender;

    public DesembolsosController(ISender sender) => _sender = sender;

    /// <summary>Lista los desembolsos en estado Programado, con filtro opcional por fecha programada, programa, beca y periodo.</summary>
    [HttpGet("programados")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaFinanzasOIntegracion)]
    [ProducesResponseType(typeof(IReadOnlyList<DesembolsoProgramadoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Programados(
        [FromQuery] DateOnly? fecha,
        [FromQuery] Guid? programa,
        [FromQuery] Guid? becaId,
        [FromQuery] string? periodo,
        CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("Los filtros de consulta no son válidos."));

        return (await _sender.Send(new ObtenerDesembolsosProgramados(fecha, programa, becaId, periodo), ct)).ARespuesta();
    }

    /// <summary>Valida los datos del pago y envía un código de verificación de un solo uso ligado a su huella (HU-43, paso 1).</summary>
    [HttpPost("{desembolsoId:guid}/confirmacion/solicitud")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
    [EnableRateLimiting(ConfiguracionDeRateLimiting.Solicitud)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(EmisionDeOtp), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SolicitarConfirmacion(
        Guid desembolsoId, [FromBody] SolicitudDeConfirmacionDeDesembolsoHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(desembolsoId), ct)).ARespuestaAceptada();
    }

    /// <summary>Valida el código, verifica en Seguimiento que la beca esté Activa o Renovada y confirma el desembolso como Pagado (HU-43, paso 2).</summary>
    [HttpPost("{desembolsoId:guid}/confirmacion")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
    [EnableRateLimiting(ConfiguracionDeRateLimiting.Confirmacion)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ConfirmacionDeDesembolsoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Confirmar(
        Guid desembolsoId, [FromBody] ConfirmacionDeDesembolsoHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(desembolsoId), ct)).ARespuesta();
    }

    /// <summary>Lista la bandeja "Desembolsos por resolver": Fallidos y Devueltos sin reprogramación ni cancelación (HU-44 FA-5).</summary>
    [HttpGet("por-resolver")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
    [ProducesResponseType(typeof(IReadOnlyList<DesembolsoPorResolverDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> PorResolver([FromQuery] Guid? programa, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("Los filtros de consulta no son válidos."));

        return (await _sender.Send(new ObtenerDesembolsosPorResolver(programa), ct)).ARespuesta();
    }

    /// <summary>Marca como Fallido un desembolso Programado cuya transferencia no llegó a salir y notifica al Becario (HU-44 FA-1).</summary>
    [HttpPost("{desembolsoId:guid}/falla")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
    [ProducesResponseType(typeof(DesembolsoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarFalla(
        Guid desembolsoId, [FromBody] RegistroDeFallaDeDesembolsoHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(desembolsoId), ct)).ARespuesta();
    }

    /// <summary>Marca como Devuelto un desembolso Pagado, publica DesembolsoDevuelto y pide al Becario verificar sus datos de pago (HU-44).</summary>
    [HttpPost("{desembolsoId:guid}/devolucion")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
    [ProducesResponseType(typeof(DesembolsoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarDevolucion(
        Guid desembolsoId, [FromBody] RegistroDeDevolucionHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(desembolsoId), ct)).ARespuesta();
    }

    /// <summary>Reprograma un desembolso Fallido o Devuelto (Programado o Detenido según el estado de la beca) o lo cancela si la beca terminó (HU-44).</summary>
    [HttpPost("{desembolsoId:guid}/reprogramacion")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]
    [ProducesResponseType(typeof(ReprogramacionDeDesembolsoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reprogramar(
        Guid desembolsoId, [FromBody] ReprogramacionDeDesembolsoHttp? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null || !ModelState.IsValid)
            return ResultadoHttp.Problema(Error.Validacion("El cuerpo de la solicitud no es válido."));

        return (await _sender.Send(cuerpo.AComando(desembolsoId), ct)).ARespuesta();
    }
}
