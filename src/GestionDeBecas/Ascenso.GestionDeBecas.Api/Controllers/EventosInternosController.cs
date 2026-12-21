using System.Text.Json;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

/// <summary>
/// Receptor interno de eventos de integración en <c>POST /internos/eventos</c> (design.md §3 y §4).
/// Protegido con la política <see cref="PoliticasDeAutorizacion.Integracion"/> (JWT de cuenta de servicio de Keycloak).
/// Consume <c>OfertaAceptada</c> y <c>CompromisoAprobado</c> desde Programas; responde <c>503</c> ante
/// entregas fuera de orden o indisponibilidad de Calendario para que el outbox reintente con el mismo <c>eventoId</c>.
/// </summary>
[ApiController]
[Route("internos/eventos")]
[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class EventosInternosController(ISender sender, IConfiguration configuracion) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpPost]
    public async Task<IActionResult> Recibir([FromBody] SobreDeEventoEntrante? sobre, CancellationToken ct)
    {
        if (sobre is null || sobre.EventoId == Guid.Empty || string.IsNullOrWhiteSpace(sobre.Tipo))
            return ResultadoHttp.De(Result.Fallo(Error.Validacion("El sobre del evento debe incluir eventoId y tipo.")));

        var tipoNormalizado = sobre.Tipo.Trim();
        // RN-24: el periodo de la beca solo avanza al aprobar la renovación.
        if (string.Equals(tipoNormalizado, "PeriodoActualCambiado", StringComparison.OrdinalIgnoreCase))
            return Ok(new { procesado = false, ignorado = true, tipo = tipoNormalizado });

        if (string.Equals(tipoNormalizado, "VentanaDeRenovacionAbierta", StringComparison.OrdinalIgnoreCase))
        {
            if (configuracion["GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID"] is not { Length: > 0 } cliente
                || !User.HasClaim("azp", cliente)) return Forbid();
            var ventana = DeserializarContenido<Application.Renovaciones.RegistrarVentanaDeRenovacion>(sobre.Contenido);
            if (ventana == null)
                return ResultadoHttp.De(Result.Fallo(Error.Validacion("El contenido de VentanaDeRenovacionAbierta no es válido.")));
            return ResultadoHttp.De(await sender.Send(ventana with { EventoId = sobre.EventoId }, ct));
        }
        if (string.Equals(tipoNormalizado, "PeriodoDeReporteAbierto", StringComparison.OrdinalIgnoreCase))
        {
            var apertura = DeserializarContenido<Application.Seguimiento.ProcesarPeriodoDeReporteAbierto>(sobre.Contenido);
            if (apertura == null)
                return ResultadoHttp.De(Result.Fallo(Error.Validacion("El contenido de PeriodoDeReporteAbierto no es válido.")));
            return ResultadoHttp.De(await sender.Send(apertura with { EventoId = sobre.EventoId }, ct));
        }

        if (string.Equals(tipoNormalizado, "OfertaAceptada", StringComparison.OrdinalIgnoreCase))
            return await DespacharOfertaAceptadaAsync(sobre, ct);

        if (string.Equals(tipoNormalizado, "CompromisoAprobado", StringComparison.OrdinalIgnoreCase))
            return await DespacharCompromisoAprobadoAsync(sobre, ct);

        // Otros eventos difundidos por EVENTOS_DESTINOS que este servicio no consume se acusan con 200 OK.
        return Ok(new { procesado = false, ignorado = true, tipo = tipoNormalizado });
    }

    private async Task<IActionResult> DespacharOfertaAceptadaAsync(SobreDeEventoEntrante sobre, CancellationToken ct)
    {
        var c = DeserializarContenido<ContenidoOfertaAceptada>(sobre.Contenido);
        if (c is null)
            return ResultadoHttp.De(Result.Fallo(Error.Validacion("El contenido de OfertaAceptada no es un objeto JSON válido.")));

        var comando = new ProcesarOfertaAceptada(
            EventoId: sobre.EventoId,
            BecaId: c.BecaId,
            OfertaId: c.OfertaId,
            BecarioId: c.BecarioId,
            PersonaId: c.PersonaId,
            PostulanteId: c.PostulanteId,
            ProgramaId: c.ProgramaId,
            UniversidadId: c.UniversidadId,
            PeriodoAcademicoId: c.PeriodoAcademicoId,
            Periodo: c.Periodo,
            MontoPorPeriodo: c.MontoPorPeriodo,
            Moneda: c.Moneda,
            DuracionEnPeriodos: c.DuracionEnPeriodos,
            ExigeCompromiso: c.ExigeCompromiso,
            ActorId: c.ActorId,
            ActorRol: c.ActorRol,
            OcurridoEn: sobre.OcurridoEn);

        var resultado = await sender.Send(comando, ct);
        return ResultadoHttp.De(resultado);
    }

    private async Task<IActionResult> DespacharCompromisoAprobadoAsync(SobreDeEventoEntrante sobre, CancellationToken ct)
    {
        var c = DeserializarContenido<ContenidoCompromisoAprobado>(sobre.Contenido);
        if (c is null)
            return ResultadoHttp.De(Result.Fallo(Error.Validacion("El contenido de CompromisoAprobado no es un objeto JSON válido.")));

        var comando = new ProcesarCompromisoAprobado(
            EventoId: sobre.EventoId,
            CompromisoId: c.CompromisoId,
            BecaId: c.BecaId,
            BecarioId: c.BecarioId,
            ProgramaId: c.ProgramaId,
            CoordinadorId: c.CoordinadorId,
            ActorRol: c.ActorRol,
            OcurridoEn: sobre.OcurridoEn);

        var resultado = await sender.Send(comando, ct);
        return ResultadoHttp.De(resultado);
    }

    private static T? DeserializarContenido<T>(JsonElement elemento) where T : class
    {
        if (elemento.ValueKind != JsonValueKind.Object)
            return null;

        try
        {
            return elemento.Deserialize<T>(Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public sealed record SobreDeEventoEntrante(
        Guid EventoId,
        string? Tipo,
        string? Origen,
        DateTimeOffset? OcurridoEn,
        string? Correlacion,
        JsonElement Contenido);

    private sealed record ContenidoOfertaAceptada(
        Guid OfertaId,
        Guid ProgramaId,
        Guid? PersonaId,
        Guid? PostulanteId,
        Guid BecaId,
        Guid BecarioId,
        Guid UniversidadId,
        Guid PeriodoAcademicoId,
        string? Periodo,
        decimal MontoPorPeriodo,
        string? Moneda,
        int DuracionEnPeriodos,
        bool ExigeCompromiso,
        Guid? ActorId,
        string? ActorRol);

    private sealed record ContenidoCompromisoAprobado(
        Guid CompromisoId,
        Guid BecaId,
        Guid BecarioId,
        Guid ProgramaId,
        Guid CoordinadorId,
        string? ActorRol);
}
