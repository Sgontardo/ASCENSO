using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Application.ListasDeEspera.Integracion;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Endpoints de integración para consumir los eventos de Área 3/4 sobre la lista de espera (HU-24 RD-106,
/// RD-107). Exigen la política <c>IntegracionDeEventos</c>: rol <c>Integracion</c> en llamadas servicio a
/// servicio, o Coordinador con verificación en dos pasos; nunca anónimo. Los manejadores son idempotentes por
/// <c>EventoId</c> y serializan con <c>FOR UPDATE</c> sobre el ciclo.
/// </summary>
[ApiController]
[Route("api/evaluacion/integracion/eventos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracionDeEventos)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public sealed class IntegracionEventosController : ControllerBase
{
    private readonly ISender _sender;

    public IntegracionEventosController(ISender sender) => _sender = sender;

    /// <summary>
    /// Reacciona a la liberación de cupo y presupuesto (<c>OfertaRechazada</c>, <c>OfertaExpirada</c> o
    /// <c>BecaRevocada</c>): propone la primera entrada <c>EnEspera</c> cuyo monto cabe (CA-24.3, CA-24.4), sin
    /// emitir oferta ni saltar una entrada ya propuesta (CA-24.5, FA-5); devuelve <c>ListaVacia</c> (FA-1),
    /// <c>PresupuestoInsuficiente</c> con ambos montos (FA-2) o <c>ListaVencidaOCerrada</c> sin propuesta (FA-3).
    /// Un <c>EventoId</c> ya procesado responde 200 con <c>yaProcesado: true</c> (RD-106). 404 si el ciclo o su
    /// lista no existen; 409 si otra persona modificó el ciclo al mismo tiempo.
    /// </summary>
    [HttpPost("cupo-liberado")]
    [ProducesResponseType(typeof(ResultadoDeLiberacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CupoLiberado(
        [FromBody] CupoLiberadoSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new ProponerSiguienteAlLiberarseCupo(
            solicitud.EventoId, solicitud.CicloId, solicitud.MontoLiberado, solicitud.Motivo), ct)).ARespuesta();

    /// <summary>
    /// Reacciona a <c>OfertaEmitida</c> desde Área 3: pasa la entrada de la postulación a <c>Llamada</c>
    /// conservando las posiciones y el orden relativo de las demás (paso 7, RD-104). Si la postulación no está en
    /// la lista o ya estaba llamada termina de forma idempotente con <c>retirada: false</c>; un <c>EventoId</c> ya
    /// procesado responde 200 con <c>procesado: true</c> (RD-106). 404 si el ciclo o su lista no existen.
    /// </summary>
    [HttpPost("oferta-emitida")]
    [ProducesResponseType(typeof(ResultadoDeRetiroDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> OfertaEmitida(
        [FromBody] OfertaEmitidaSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new RetirarDeListaDeEsperaAlEmitirOferta(
            solicitud.EventoId, solicitud.CicloId, solicitud.PostulacionId), ct)).ARespuesta();
}

/// <summary>
/// Liberación de cupo y presupuesto recibida de Área 3/4: identificador idempotente del evento, ciclo, monto
/// liberado y motivo (HU-24 RD-103, RD-106).
/// </summary>
public sealed record CupoLiberadoSolicitud(
    Guid EventoId,
    Guid CicloId,
    decimal MontoLiberado,
    MotivoDeLiberacionDeCupo Motivo);

/// <summary>
/// Aviso de oferta emitida por Área 3 para una postulación de la lista (HU-24 paso 7, RD-104, RD-106).
/// </summary>
public sealed record OfertaEmitidaSolicitud(Guid EventoId, Guid CicloId, Guid PostulacionId);
