using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Rankings.Consultas;
using Ascenso.Evaluacion.Application.Rankings.Discrepancias;
using Ascenso.Evaluacion.Application.Rankings.Emitir;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Consolidación y emisión del ranking de postulaciones del ciclo (HU-20, RF-09, RF-10). La consulta del ranking y
/// la resolución de casos límite admiten al Coordinador responsable o a la Jefatura activa del comité con
/// verificación en dos pasos (HU-23 CA-23.5, RD-99); consolidar, emitir y las acciones de HU-22 siguen siendo
/// exclusivas del Coordinador responsable (RF-37, RD-46).
/// </summary>
[ApiController]
[Route("api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorOJefaturaDelComite)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class RankingController : ControllerBase
{
    private readonly ISender _sender;

    public RankingController(ISender sender) => _sender = sender;

    /// <summary>
    /// Consulta el ranking actual del ciclo (Preliminar o Emitido) con posiciones, casos límite y alertas. Puede
    /// consultarlo el Coordinador responsable o la Jefatura activa del comité con 2FA (HU-23 CA-23.5, RD-99); el
    /// alcance por programa y la jefatura se verifican en el servidor.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(RankingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerRanking(programaId, cicloId), ct)).ARespuesta();

    /// <summary>
    /// Consolida las evaluaciones Enviadas y crea o recalcula el ranking Preliminar del ciclo (CA-20.1 a CA-20.4,
    /// FA-1, FA-3 a FA-6). 422 si la revisión sigue abierta o si el ranking ya está Emitido (CA-20.7).
    /// </summary>
    [HttpPost("consolidacion")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
    [ProducesResponseType(typeof(RankingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Consolidar(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ConsolidarEvaluaciones(programaId, cicloId), ct)).ARespuesta();

    /// <summary>
    /// Emite definitivamente el ranking Preliminar con la fecha de vigencia de la lista de espera (CA-20.5 a CA-20.7,
    /// FA-2, FA-3). 422 si hay discrepancias o empates en el corte sin resolver, o si ya fue emitido.
    /// </summary>
    [HttpPost("emision")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
    [ProducesResponseType(typeof(RankingEmitidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Emitir(
        Guid programaId, Guid cicloId, [FromBody] EmitirRankingSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new EmitirRanking(programaId, cicloId, solicitud.VigenciaListaDeEspera), ct)).ARespuesta();

    /// <summary>
    /// Consulta la discrepancia de una postulación con sus evaluaciones Enviadas y las formas de resolución
    /// disponibles (HU-22 paso 1, FA-3). Exige JWT, rol Coordinador con 2FA y programa a cargo; 403 si el
    /// Coordinador tiene conflicto con el postulante.
    /// </summary>
    [HttpGet("postulaciones/{postulacionId:guid}/discrepancia")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
    [ProducesResponseType(typeof(DiscrepanciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerDiscrepancia(
        Guid programaId, Guid cicloId, Guid postulacionId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerDiscrepancia(programaId, cicloId, postulacionId), ct)).ARespuesta();

    /// <summary>
    /// Pide una evaluación adicional a un miembro elegible con una fecha límite propia futura (HU-22 pasos 2 y 3,
    /// RD-91). Exige JWT, rol Coordinador con 2FA, programa a cargo y ausencia de conflicto; 422 si el ranking no está
    /// Preliminar, no hay marca, ya existe una adicional vigente o el miembro no es elegible; 409 si otra persona
    /// modificó el caso.
    /// </summary>
    [HttpPost("postulaciones/{postulacionId:guid}/evaluaciones-adicionales")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
    [ProducesResponseType(typeof(EvaluacionAdicionalSolicitadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PedirEvaluacionAdicional(
        Guid programaId, Guid cicloId, Guid postulacionId,
        [FromBody] EvaluacionAdicionalSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new PedirEvaluacionAdicional(
            programaId, cicloId, postulacionId, solicitud.EvaluadorId, solicitud.FechaLimite), ct)).ARespuesta();

    /// <summary>
    /// Confirma el puntaje consolidado con una justificación no vacía, sin cambiar el consolidado ni las evaluaciones
    /// (HU-22 FA-1, CA-22.2). Exige JWT, rol Coordinador con 2FA, programa a cargo y ausencia de conflicto; 422 sin
    /// justificación, sin marca, con el ranking Emitido o con una adicional vigente; 400 si falta la justificación o
    /// supera 1000 caracteres.
    /// </summary>
    [HttpPost("postulaciones/{postulacionId:guid}/confirmacion-puntaje")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
    [ProducesResponseType(typeof(DiscrepanciaResueltaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmarPuntajeEnDiscrepancia(
        Guid programaId, Guid cicloId, Guid postulacionId,
        [FromBody] ConfirmacionDePuntajeSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new ConfirmarPuntajeEnDiscrepancia(
            programaId, cicloId, postulacionId, solicitud.Justificacion), ct)).ARespuesta();

    /// <summary>
    /// Consulta el detalle de un caso límite del ranking Preliminar (HU-23 paso 2, CA-23.1, FA-1, FA-4, RD-100):
    /// en un empate muestra las postulaciones empatadas con su puntaje, evaluaciones Enviadas con comentarios,
    /// monto y los N cupos en disputa; en presupuesto insuficiente muestra la que no cabe, el presupuesto restante
    /// y las candidatas posteriores cuyo monto sí cabe. Exige JWT con 2FA de Coordinador responsable o Jefatura
    /// activa del comité; 403 si el decisor tiene conflicto con algún involucrado (sin revelar datos).
    /// </summary>
    [HttpGet("casos-limite/{casoLimiteId:guid}")]
    [ProducesResponseType(typeof(CasoLimiteDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerCasoLimite(
        Guid programaId, Guid cicloId, Guid casoLimiteId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerCasoLimite(programaId, cicloId, casoLimiteId), ct)).ARespuesta();

    /// <summary>
    /// Resuelve un caso límite del ranking Preliminar (HU-23 CA-23.1 a CA-23.6, FA-1 a FA-5, RD-96 a RD-101):
    /// en un empate exige exactamente N seleccionadas con justificación no vacía por cada una y dentro del
    /// presupuesto; en presupuesto insuficiente permite dejar el cupo sin asignar con justificación general o
    /// elegir posteriores que quepan. Reubica posiciones, recalcula la línea de corte y registra
    /// <c>CasoLimiteResuelto</c> en la bitácora sin notificaciones. 403 si el decisor no es Coordinador
    /// responsable ni Jefatura activa o tiene conflicto; 422 si el caso ya está resuelto, el ranking fue Emitido,
    /// faltan justificaciones o la selección no cabe en cupo/presupuesto; 409 si otra persona modificó el caso.
    /// </summary>
    [HttpPost("casos-limite/{casoLimiteId:guid}/resolucion")]
    [ProducesResponseType(typeof(RankingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResolverCasoLimite(
        Guid programaId, Guid cicloId, Guid casoLimiteId,
        [FromBody] ResolucionDeCasoLimiteSolicitud solicitud, CancellationToken ct) =>
        (await _sender.Send(new ResolverCasoLimite(
            programaId, cicloId, casoLimiteId,
            (solicitud.Seleccionadas ?? []).Select(s => new SeleccionDelCasoLimiteSolicitada(
                s.PostulacionId, s.Justificacion)).ToList(),
            solicitud.OrdenListaDeEspera ?? [],
            solicitud.JustificacionGeneral), ct)).ARespuesta();
}

/// <summary>Fecha de vigencia de la lista de espera al emitir el ranking (futura respecto a hoy, RD-85).</summary>
public sealed record EmitirRankingSolicitud(DateOnly VigenciaListaDeEspera);

/// <summary>Evaluador elegido y fecha límite propia y futura de la evaluación adicional (HU-22 paso 2).</summary>
public sealed record EvaluacionAdicionalSolicitud(Guid EvaluadorId, DateTimeOffset FechaLimite);

/// <summary>Justificación de la decisión sobre la discrepancia (no vacía, máximo 1000 caracteres, HU-22 FA-1).</summary>
public sealed record ConfirmacionDePuntajeSolicitud(string? Justificacion);

/// <summary>Postulación seleccionada y su justificación al resolver un caso límite (HU-23 FA-3).</summary>
public sealed record SeleccionDelCasoLimiteSolicitud(Guid PostulacionId, string? Justificacion);

/// <summary>
/// Selección y orden con que el decisor resuelve un caso límite (HU-23 CA-23.1, CA-23.4, FA-1): justificación
/// por cada seleccionada, orden de la lista de espera y justificación general cuando no se asigna el cupo.
/// </summary>
public sealed record ResolucionDeCasoLimiteSolicitud(
    IReadOnlyList<SeleccionDelCasoLimiteSolicitud>? Seleccionadas,
    IReadOnlyList<Guid>? OrdenListaDeEspera,
    string? JustificacionGeneral);
