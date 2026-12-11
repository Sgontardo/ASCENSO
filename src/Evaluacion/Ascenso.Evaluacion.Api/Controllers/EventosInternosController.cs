using System.Text.Json;
using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.ListasDeEspera.Integracion;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Receptor estándar de eventos internos entre microservicios (plan de implementación, criterio 6): recibe el
/// sobre común del Área 2 (<c>{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }</c>) y enruta los
/// eventos de lista de espera a los comandos idempotentes de HU-24. Los tipos ajenos al Área 2 se ignoran con
/// <c>200 OK</c> para que el emisor no quede reintentando. Ruta técnica fuera de <c>/api/evaluacion</c>.
/// </summary>
[ApiController]
[Route("internos/eventos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracionDeEventos)]
[ApiExplorerSettings(IgnoreApi = true)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public sealed class EventosInternosController : ControllerBase
{
    /// <summary>Tipo del sobre que libera cupo y presupuesto desde el Área 3.</summary>
    public const string OfertaRechazada = "OfertaRechazada";

    /// <summary>Tipo del sobre que libera cupo y presupuesto desde el Área 3.</summary>
    public const string OfertaExpirada = "OfertaExpirada";

    /// <summary>Tipo del sobre que libera cupo y presupuesto desde Seguimiento de becas (Área 5).</summary>
    public const string BecaRevocada = "BecaRevocada";

    /// <summary>Tipo del sobre que retira una postulación de la lista al emitirse su oferta (Área 3).</summary>
    public const string OfertaEmitida = "OfertaEmitida";
    public const string OfertaRevertida = "OfertaRevertida";

    private readonly ISender _sender;
    private readonly ILogger<EventosInternosController> _logger;
    private readonly IConfiguration _configuracion;

    public EventosInternosController(ISender sender, ILogger<EventosInternosController> logger, IConfiguration configuracion)
    {
        _sender = sender;
        _logger = logger;
        _configuracion = configuracion;
    }

    /// <summary>
    /// Recibe un evento interno. 400 si el sobre no trae <c>eventoId</c> y <c>tipo</c>, o si al tipo manejado le
    /// faltan datos en <c>contenido</c>; 200 para duplicados (idempotencia por <c>eventoId</c>) y tipos ignorados.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Recibir([FromBody] SobreRecibido sobre, CancellationToken ct)
    {
        if (sobre.EventoId is null || sobre.EventoId == Guid.Empty || string.IsNullOrWhiteSpace(sobre.Tipo))
            return SobreInvalido("El sobre debe traer eventoId y tipo.");

        switch (sobre.Tipo)
        {
            case OfertaRechazada:
            case OfertaExpirada:
            case BecaRevocada:
                if (!TryLeerLiberacion(sobre.Contenido, out var cicloId, out var montoLiberado))
                    return SobreInvalido($"El evento {sobre.Tipo} requiere cicloId y montoLiberado en contenido.");
                if (montoLiberado == 0m && (sobre.Tipo is OfertaRechazada or OfertaExpirada))
                {
                    _logger.LogInformation(
                        "Evento {Tipo} ({EventoId}) ignorado por Ascenso.Evaluacion: montoLiberado es 0 " +
                        "(sin nueva liberación de cupo)", sobre.Tipo, sobre.EventoId);
                    return SobreIgnorado(sobre);
                }
                return (await _sender.Send(new ProponerSiguienteAlLiberarseCupo(
                    sobre.EventoId.Value, cicloId, montoLiberado, MotivoDe(sobre.Tipo)), ct)).ARespuesta();

            case OfertaEmitida:
                if (!TryLeerOfertaEmitida(sobre.Contenido, out var cicloDeLaOferta, out var postulacionId))
                    return SobreInvalido($"El evento {OfertaEmitida} requiere cicloId y postulacionId en contenido.");
                Guid? ofertaId = TryLeerOfertaId(sobre.Contenido, out var id) && EsGestorDelEnsayo() ? id : null;
                return (await _sender.Send(new RetirarDeListaDeEsperaAlEmitirOferta(
                    sobre.EventoId.Value, cicloDeLaOferta, postulacionId, ofertaId), ct)).ARespuesta();

            case OfertaRevertida:
                if (!EsGestorDelEnsayo()) return Forbid();
                if (!TryLeerOfertaEmitida(sobre.Contenido, out var cicloRevertido, out var postulacionRevertida)
                    || !TryLeerOfertaId(sobre.Contenido, out var ofertaRevertida))
                    return SobreInvalido("El evento OfertaRevertida requiere cicloId, postulacionId y ofertaId.");
                return (await _sender.Send(new ReintegrarTrasReversionDeOferta(
                    sobre.EventoId.Value, cicloRevertido, postulacionRevertida, ofertaRevertida), ct)).ARespuesta();

            default:
                _logger.LogInformation(
                    "Evento {Tipo} ({EventoId}) ignorado por Ascenso.Evaluacion: no pertenece al Área 2",
                    sobre.Tipo, sobre.EventoId);
                return SobreIgnorado(sobre);
        }
    }

    private bool EsGestorDelEnsayo() =>
        _configuracion["EVALUACION_GESTION_BECAS_ENSAYO_CLIENT_ID"] is { Length: > 0 } cliente
        && User.HasClaim("azp", cliente);

    private static bool TryLeerOfertaId(JsonElement? contenido, out Guid ofertaId)
    {
        ofertaId = Guid.Empty;
        return contenido is { ValueKind: JsonValueKind.Object } raiz
            && raiz.TryGetProperty("ofertaId", out var dato) && dato.TryGetGuid(out ofertaId) && ofertaId != Guid.Empty;
    }

    private OkObjectResult SobreIgnorado(SobreRecibido sobre) => Ok(new
    {
        eventoId = sobre.EventoId,
        procesado = false,
        ignorado = true,
        tipo = sobre.Tipo
    });

    private static MotivoDeLiberacionDeCupo MotivoDe(string tipo) => tipo switch
    {
        OfertaRechazada => MotivoDeLiberacionDeCupo.OfertaRechazada,
        OfertaExpirada => MotivoDeLiberacionDeCupo.OfertaExpirada,
        BecaRevocada => MotivoDeLiberacionDeCupo.BecaRevocada,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de liberación de cupo desconocido.")
    };

    private static bool TryLeerLiberacion(JsonElement? contenido, out Guid cicloId, out decimal montoLiberado)
    {
        cicloId = Guid.Empty;
        montoLiberado = 0m;
        if (contenido is not { ValueKind: JsonValueKind.Object } raiz)
            return false;

        return raiz.TryGetProperty("cicloId", out var ciclo) && ciclo.TryGetGuid(out cicloId)
               && cicloId != Guid.Empty
               && raiz.TryGetProperty("montoLiberado", out var monto) && monto.TryGetDecimal(out montoLiberado);
    }

    private static bool TryLeerOfertaEmitida(JsonElement? contenido, out Guid cicloId, out Guid postulacionId)
    {
        cicloId = Guid.Empty;
        postulacionId = Guid.Empty;
        if (contenido is not { ValueKind: JsonValueKind.Object } raiz)
            return false;

        return raiz.TryGetProperty("cicloId", out var ciclo) && ciclo.TryGetGuid(out cicloId)
               && cicloId != Guid.Empty
               && raiz.TryGetProperty("postulacionId", out var postulacion)
               && postulacion.TryGetGuid(out postulacionId)
               && postulacionId != Guid.Empty;
    }

    private ObjectResult SobreInvalido(string detalle) => Problem(
        detail: detalle,
        statusCode: StatusCodes.Status400BadRequest,
        title: "SobreDeEventoInvalido");
}

/// <summary>
/// Sobre común de los eventos internos del Área 2: identificador idempotente, tipo, origen, instante, correlación
/// y contenido específico del evento.
/// </summary>
public sealed record SobreRecibido(
    Guid? EventoId,
    string? Tipo,
    string? Origen,
    DateTimeOffset? OcurridoEn,
    string? Correlacion,
    JsonElement? Contenido);
