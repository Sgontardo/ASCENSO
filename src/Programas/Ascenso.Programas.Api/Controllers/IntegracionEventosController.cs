using System.Text.Json;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// Receptor de eventos de otros servicios (cambio técnico, design decisión 8; plan de microservicios criterio 6).
/// Ruta técnica, fuera de /api/programas: el gateway no la expone; solo la usan los otros servicios.
/// Rol <c>Integracion</c> (o Dirección con 2FA para pruebas manuales). Responde 200 también a duplicados y a tipos
/// que el Área 3 no maneja, para que el emisor no reintente.
/// </summary>
[ApiController]
[Route("internos/eventos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracionDeEventos)]
[ApiExplorerSettings(IgnoreApi = true)]
public class IntegracionEventosController(ReceptorDeEventos receptor, IConfiguration configuracion) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Recibir([FromBody] SobreRecibido? sobre, CancellationToken ct)
    {
        if (sobre is not { EventoId: { } id } || id == Guid.Empty || string.IsNullOrWhiteSpace(sobre.Tipo))
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Evento.SobreInvalido",
                Detail = "El sobre debe traer eventoId y tipo."
            });

        if (sobre.Tipo == "OfertaEmitida")
        {
            if (configuracion["GESTION_BECAS_PROGRAMAS_CLIENT_ID"] is not { Length: > 0 } cliente
                || !User.HasClaim("azp", cliente) || sobre.Origen != "Ascenso.GestionDeBecas")
                return Forbid();
            if (!Infrastructure.DependencyInjection.EscrituraDeOtorgamientoPausada(configuracion))
                return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var procesado = await receptor.RecibirAsync(new SobreDeEvento(
            id,
            sobre.Tipo,
            sobre.Origen ?? string.Empty,
            sobre.OcurridoEn ?? DateTimeOffset.UtcNow,
            sobre.Correlacion,
            sobre.Contenido ?? JsonDocument.Parse("{}").RootElement), ct);

        return Ok(new { eventoId = id, procesado });
    }

    /// <summary>Cuerpo recibido: todos los campos opcionales para poder responder 400 con un mensaje claro.</summary>
    public sealed record SobreRecibido(
        Guid? EventoId,
        string? Tipo,
        string? Origen,
        DateTimeOffset? OcurridoEn,
        string? Correlacion,
        JsonElement? Contenido);
}
