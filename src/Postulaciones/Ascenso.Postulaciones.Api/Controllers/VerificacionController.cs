using System.Text.Json;
using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
[Authorize(Policy = PoliticasDeAutorizacion.CoordinadorDelPrograma)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VerificacionController(VerificarDocumentos verificar, IContextoDeUsuario usuario) : ControllerBase
{
    [HttpGet("verificacion/ciclos")]
    public async Task<IActionResult> Ciclos(CancellationToken ct) => Guid.TryParse(usuario.CuentaId, out var coordinador)
        ? ResultadoHttp.AActionResult(await verificar.CiclosAsync(coordinador, ct)) : Forbid();

    [HttpGet("ciclos/{id:guid}/verificacion")]
    public async Task<IActionResult> Bandeja(Guid id, CancellationToken ct) => Guid.TryParse(usuario.CuentaId, out var coordinador)
        ? ResultadoHttp.AActionResult(await verificar.BandejaAsync(id, coordinador, ct)) : Forbid();

    [HttpGet("postulaciones/{id:guid}/verificacion")]
    public Task<IActionResult> Detalle(Guid id, CancellationToken ct) => Resolver(id, null, ct);

    [HttpPost("postulaciones/{id:guid}/anulacion-no-elegible")]
    public async Task<IActionResult> Anular(Guid id, SolicitudDeAnulacion solicitud, CancellationToken ct) =>
        Guid.TryParse(usuario.CuentaId, out var coordinador)
            ? ResultadoHttp.AActionResult(await verificar.AnularAsync(id, coordinador, solicitud, ct)) : Forbid();

    [HttpPost("postulaciones/{id:guid}/documentos/{tipo}/versiones/{n:int:min(1)}/aprobacion")]
    public Task<IActionResult> Aprobar(Guid id, string tipo, int n,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] Aprobacion? solicitud, CancellationToken ct) =>
        Resolver(id, new(tipo, n, true, null, solicitud?.AcreditaCondicion ?? false), ct);

    [HttpPost("postulaciones/{id:guid}/documentos/{tipo}/versiones/{n:int:min(1)}/rechazo")]
    public Task<IActionResult> Rechazar(Guid id, string tipo, int n,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] Rechazo? solicitud, CancellationToken ct) =>
        Resolver(id, new(tipo, n, false, solicitud?.Motivo, false), ct);

    private async Task<IActionResult> Resolver(Guid id, DecisionDocumental? decision, CancellationToken ct) =>
        Guid.TryParse(usuario.CuentaId, out var coordinador)
            ? ResultadoHttp.AActionResult(await verificar.ConsultarAsync(id, coordinador, decision, ct)) : Forbid();

    public sealed record Aprobacion(bool AcreditaCondicion);
    public sealed record Rechazo(string? Motivo);
}

[ApiController]
[Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]
public sealed class ConflictosDeInteresController(IConflictosDeInteres conflictos, IConfiguration configuracion) : ControllerBase
{
    [HttpPost("integracion/eventos/conflictos-de-interes")]
    public async Task<IActionResult> Recibir(EventoDeConflicto evento, CancellationToken ct)
    {
        var clientes = configuracion["POSTULACIONES_CONFLICTOS_CLIENTES"]?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        if (!clientes.Any(c => User.HasClaim("azp", c))) return Forbid();
        var datos = evento.Contenido ?? evento.Datos ?? default;
        if ((evento.Tipo ?? evento.Nombre) != "ConflictoDeInteresDeclarado" ||
            (evento.Version ?? (evento.Tipo is null ? 0 : 1)) != 1 ||
            evento.EventoId == Guid.Empty || evento.OcurridoEn == default ||
            LeerId(datos, "declaranteId", "evaluadorId", "usuarioId") is not Guid declarante ||
            (LeerId(datos, "postulanteId", "personaId") ?? evento.PersonaId) is not Guid persona ||
            persona == Guid.Empty)
            return BadRequest("Evento de conflicto de interés inválido.");
        await conflictos.RegistrarAsync(evento.EventoId, declarante, persona, evento.OcurridoEn.ToUniversalTime(), ct);
        return NoContent();
    }

    private static Guid? LeerId(JsonElement datos, params string[] nombres)
    {
        if (datos.ValueKind != JsonValueKind.Object) return null;
        foreach (var nombre in nombres)
            if (datos.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.String &&
                valor.TryGetGuid(out var id) && id != Guid.Empty)
                return id;
        return null;
    }

    // Administración y Evaluación publican tipo/contenido. Se conserva el sobre nombre/datos del Área 1.
    public sealed record EventoDeConflicto(Guid EventoId, DateTimeOffset OcurridoEn, string? Nombre, int? Version,
        Guid? PersonaId, JsonElement? Datos, string? Tipo, JsonElement? Contenido);
}
