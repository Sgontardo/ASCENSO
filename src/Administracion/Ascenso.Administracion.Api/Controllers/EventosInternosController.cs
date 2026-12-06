using System.Text.Json;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Receptor estándar de eventos internos entre microservicios: recibe el sobre común del Área 2
/// (<c>{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }</c>) y lo guarda una sola vez en la
/// bandeja de eventos recibidos. Responde 200 también a los duplicados para que el emisor no reintente.
/// <para>
/// Ruta técnica fuera de <c>/api</c>: el gateway no la expone. Por ahora es anónima porque los publicadores
/// del equipo (outbox de Evaluación y Programas) aún no envían token; pendiente de acordar en el equipo.
/// </para>
/// </summary>
[ApiController]
[Route("internos/eventos")]
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
[Produces("application/json")]
public sealed class EventosInternosController : ControllerBase
{
    private readonly BandejaDeEventosRecibidos _bandeja;

    public EventosInternosController(BandejaDeEventosRecibidos bandeja) => _bandeja = bandeja;

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Recibir([FromBody] SobreRecibido sobre, CancellationToken ct)
    {
        if (sobre.EventoId is null || sobre.EventoId == Guid.Empty || string.IsNullOrWhiteSpace(sobre.Tipo))
            return Problem(detail: "El sobre debe traer eventoId y tipo.", statusCode: StatusCodes.Status400BadRequest,
                title: "SobreDeEventoInvalido");

        var nuevo = await _bandeja.Recibir(
            sobre.EventoId.Value, sobre.Tipo, sobre.Origen, sobre.OcurridoEn, sobre.Correlacion, sobre.Contenido, ct);

        return Ok(new { eventoId = sobre.EventoId, recibido = true, duplicado = !nuevo });
    }
}

/// <summary>Sobre común de los eventos internos (formato del Área 2).</summary>
public sealed record SobreRecibido(
    Guid? EventoId,
    string? Tipo,
    string? Origen,
    DateTimeOffset? OcurridoEn,
    string? Correlacion,
    JsonElement? Contenido);
