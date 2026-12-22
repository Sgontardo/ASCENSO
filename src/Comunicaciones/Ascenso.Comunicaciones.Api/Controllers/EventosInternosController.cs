using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Comunicaciones.Api.Seguridad;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Comunicaciones.Api.Controllers;

/// <summary>
/// Receptor estándar de eventos internos entre microservicios: recibe el sobre común del Área 2
/// (<c>{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }</c>) y lo guarda una sola vez en la
/// bandeja de eventos recibidos. Responde 200 también a los duplicados para que el emisor no reintente.
/// <para>
/// También acepta el sobre de Postulaciones (Área 1: <c>{ eventoId, nombre, version, origen, ocurridoEn, actor,
/// programaId, personaId, datos }</c>): el nombre hace de tipo y se guardan los datos junto con el actor, el programa
/// y la persona, para que las proyecciones lean un solo formato (HU-65: el actor de PostulacionRecibida es la cuenta del
/// postulante).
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

        var nuevo = await _bandeja.Recibir(
            sobre.EventoId.Value, tipo, sobre.Origen, sobre.OcurridoEn, sobre.Correlacion, sobre.Contenido ?? DatosDelSobre(sobre), ct);

        return Ok(new { eventoId = sobre.EventoId, recibido = true, duplicado = !nuevo });
    }

    /// <summary>Sobre de Postulaciones: los datos más actor, programaId y personaId si los datos no los traen.</summary>
    private static JsonElement? DatosDelSobre(SobreRecibido sobre)
    {
        if (sobre.Datos is null && sobre.Actor is null && sobre.ProgramaId is null && sobre.PersonaId is null) return null;
        var datos = sobre.Datos is { ValueKind: JsonValueKind.Object } objeto
            ? JsonNode.Parse(objeto.GetRawText())!.AsObject()
            : new JsonObject();
        Agregar(datos, "actor", sobre.Actor);
        Agregar(datos, "programaId", sobre.ProgramaId);
        Agregar(datos, "personaId", sobre.PersonaId);
        return JsonSerializer.SerializeToElement(datos);
    }

    private static void Agregar(JsonObject datos, string nombre, JsonElement? valor)
    {
        if (valor is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } v && !datos.ContainsKey(nombre))
            datos[nombre] = JsonNode.Parse(v.GetRawText());
    }
}

/// <summary>Sobre común de los eventos internos (formato del Área 2), o el de Postulaciones (nombre y datos).</summary>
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
    JsonElement? ProgramaId = null,
    JsonElement? PersonaId = null);
