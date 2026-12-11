using System.Globalization;
using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Programas.Reservas;
using Ascenso.Programas.Domain.Programas.Reservas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// HU-33: reservar y liberar presupuesto y cupo de un programa (servicio a servicio: HU-34 y renovaciones del
/// Área 5), y consultar las cifras y reservas del programa.
/// </summary>
[ApiController]
[Route("api/programas/{id:guid}/reservas")]
[Produces("application/json")]
public class ReservasDePresupuestoController : ControllerBase
{
    private static readonly CultureInfo Venezuela = CultureInfo.GetCultureInfo("es-VE");
    private readonly ISender _sender;

    public ReservasDePresupuestoController(ISender sender) => _sender = sender;

    /// <summary>Valida y reserva en una sola operación (pasos 1–6); un rechazo del negocio responde 422 con el disponible.</summary>
    [HttpPost]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
    [ProducesResponseType(typeof(ResultadoDeReservaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reservar(Guid id, [FromBody] ReservarPresupuestoRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<OrigenDeReserva>(request.Origen, ignoreCase: true, out var origen) || !Enum.IsDefined(origen)
            || int.TryParse(request.Origen, out _))
            return Problem(title: "Validacion.Error", detail: "El origen debe ser Oferta o Renovacion.", statusCode: StatusCodes.Status400BadRequest);

        var resultado = await _sender.Send(new ReservarPresupuestoCommand(id, origen, request.OrigenId, request.PeriodoAcademicoId,
            request.Monto, request.OperacionId, request.BecaDeRenovacionId), ct);
        if (resultado.EsFallo) return resultado.ToProblemDetails();

        var r = resultado.Valor;
        if (r.Aceptada)
            return CreatedAtAction(nameof(Consultar), new { id }, new ResultadoDeReservaDto(r.ReservaId!.Value, r.MontoSolicitado, r.Disponible, r.CupoDisponible));

        // FA-1 / FA-2 (CA-33.2): se informa el monto pedido y el disponible.
        var problema = new ProblemDetails
        {
            Status = StatusCodes.Status422UnprocessableEntity,
            Title = "Reserva.Rechazada",
            Detail = r.Motivo == MotivoDeRechazo.SinCupoDisponible
                ? "No se reservó: sin cupo disponible en el programa."
                : $"No se reservó: el monto pedido supera el presupuesto disponible (disponible: {r.Disponible.ToString("#,##0.##", Venezuela)}).",
            Type = "https://httpstatuses.com/422"
        };
        problema.Extensions["motivo"] = r.Motivo.ToString();
        problema.Extensions["montoSolicitado"] = r.MontoSolicitado;
        problema.Extensions["disponible"] = r.Disponible;
        problema.Extensions["cupoDisponible"] = r.CupoDisponible;
        return new ObjectResult(problema) { StatusCode = StatusCodes.Status422UnprocessableEntity };
    }

    /// <summary>FA-4: libera lo no desembolsado de la reserva del origen (oferta, beca o renovación) y su cupo.</summary>
    [HttpPost("{origenId:guid}/liberacion")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
    [ProducesResponseType(typeof(ReservaLiberadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReservaLiberadaDto>> Liberar(Guid id, Guid origenId, [FromBody] LiberarReservaRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new LiberarReservaCommand(id, origenId, request.OperacionId, request.RepetirMontoConfirmado), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    [HttpPut("{reservaId:guid}/vinculo-beca")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
    public async Task<IActionResult> VincularABeca(Guid id, Guid reservaId, [FromBody] VincularReservaRequest solicitud,
        CancellationToken ct)
    {
        var resultado = await _sender.Send(new VincularReservaABecaCommand(id, reservaId, solicitud.OfertaId, solicitud.BecaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    [HttpGet("operaciones/{operacionId:guid}")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
    public async Task<ActionResult<ResultadoDeOperacionDeReservaDto>> ConsultarOperacion(Guid id, Guid operacionId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ConsultarOperacionDeReserva(id, operacionId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Cifras del programa (total, comprometido, desembolsado, disponible, cupo) y sus reservas.</summary>
    [HttpGet]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaPresupuestoDelPrograma)]
    [ProducesResponseType(typeof(ReservasDelProgramaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReservasDelProgramaDto>> Consultar(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ReservasDelProgramaQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

/// <summary>HU-33: cuerpo de la reserva. <c>Origen</c>: "Oferta" o "Renovacion".</summary>
public sealed record ReservarPresupuestoRequest(string? Origen, Guid OrigenId, Guid PeriodoAcademicoId, decimal Monto, Guid OperacionId,
    Guid? BecaDeRenovacionId = null);

public sealed record LiberarReservaRequest(Guid OperacionId, bool RepetirMontoConfirmado = false);
public sealed record VincularReservaRequest(Guid OfertaId, Guid BecaId);

public sealed record ResultadoDeReservaDto(Guid ReservaId, decimal Monto, decimal Disponible, int CupoDisponible);
