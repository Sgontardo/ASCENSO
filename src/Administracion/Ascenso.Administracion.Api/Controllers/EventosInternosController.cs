using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Receptor estándar de eventos internos entre microservicios: recibe el sobre común del Área 2
/// (<c>{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }</c>) y lo guarda una sola vez en la
/// bandeja de eventos recibidos. Responde 200 también a los duplicados para que el emisor no reintente.
/// <para>
/// También acepta el sobre legado de Postulaciones (Área 1: <c>{ eventoId, nombre, version, origen, ocurridoEn, actor,
/// programaId, personaId, datos }</c>): el nombre hace de tipo y los datos son el contenido; si llegan sin
/// <c>actor</c>/<c>cuentaId</c>, se agrega el actor del sobre sin descartar campos existentes.
/// </para>
/// <para>
/// Ruta técnica fuera de <c>/api</c>: el gateway no la expone. Por ahora es anónima porque los publicadores
/// del equipo (outbox de Evaluación y Programas) aún no envían token; pendiente de acordar en el equipo.
/// </para>
/// </summary>
[ApiController]
[Route("internos/eventos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]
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
        var tipo = string.IsNullOrWhiteSpace(sobre.Tipo) ? sobre.Nombre : sobre.Tipo;
        if (sobre.EventoId is null || sobre.EventoId == Guid.Empty || string.IsNullOrWhiteSpace(tipo))
            return Problem(detail: "El sobre debe traer eventoId y tipo (o nombre).", statusCode: StatusCodes.Status400BadRequest,
                title: "SobreDeEventoInvalido");

        var contenido = sobre.Contenido ?? sobre.Datos;
        if (EsSobreLegado(sobre) && TieneValor(sobre.Actor))
            contenido = FusionarActor(contenido, sobre.Actor!.Value);

        var nuevo = await _bandeja.Recibir(
            sobre.EventoId.Value, tipo!, sobre.Origen, sobre.OcurridoEn, sobre.Correlacion, contenido, ct);

        return Ok(new { eventoId = sobre.EventoId, recibido = true, duplicado = !nuevo });
    }

    private static bool EsSobreLegado(SobreRecibido sobre) =>
        string.IsNullOrWhiteSpace(sobre.Tipo) && !string.IsNullOrWhiteSpace(sobre.Nombre);

    private static bool TieneValor(JsonElement? valor) =>
        valor is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) };

    /// <summary>
    /// El sobre legado de Postulaciones trae el actor fuera de los datos. Si los datos son un objeto sin
    /// <c>actor</c> ni <c>cuentaId</c> (sin distinguir mayúsculas), se agrega el actor preservando los campos.
    /// </summary>
    private static JsonElement? FusionarActor(JsonElement? contenido, JsonElement actor)
    {
        if (contenido is { ValueKind: JsonValueKind.Object } objeto)
        {
            if (TienePropiedad(objeto, "actor") || TienePropiedad(objeto, "cuentaId")) return contenido;
            var datos = JsonNode.Parse(objeto.GetRawText())!.AsObject();
            datos["actor"] = JsonNode.Parse(actor.GetRawText());
            return JsonSerializer.SerializeToElement(datos);
        }

        if (contenido is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) }) return contenido;
        return JsonSerializer.SerializeToElement(new JsonObject { ["actor"] = JsonNode.Parse(actor.GetRawText()) });
    }

    private static bool TienePropiedad(JsonElement objeto, string nombre) =>
        objeto.EnumerateObject().Any(p => string.Equals(p.Name, nombre, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Sobre común de los eventos internos (formato del Área 2) o el de Postulaciones (nombre y datos).</summary>
public sealed record SobreRecibido(
    Guid? EventoId,
    string? Tipo,
    string? Origen,
    DateTimeOffset? OcurridoEn,
    string? Correlacion,
    JsonElement? Contenido,
    string? Nombre = null,
    JsonElement? Datos = null,
    JsonElement? Actor = null,
    JsonElement? PersonaId = null,
    JsonElement? ProgramaId = null);
