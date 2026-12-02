using System.Text.Json;
using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Documentos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
[Authorize(Policy = PoliticasDeAutorizacion.ExpedientesDeEvaluacion)]
public sealed class EmisionDeRankingController(IEmisionDeRanking emision) : ControllerBase
{
    [HttpPost("ciclos/{ciclo:guid}/ranking/reserva-de-emision")]
    public async Task<IActionResult> Reservar(Guid ciclo, Reserva solicitud, CancellationToken ct)
    {
        if (solicitud.ProgramaId == Guid.Empty || solicitud.Postulaciones is null ||
            solicitud.Postulaciones.Any(id => id == Guid.Empty))
            return BadRequest();
        return ResultadoHttp.AActionResult(await emision.ReservarAsync(ciclo, solicitud.ProgramaId, solicitud.Postulaciones, ct),
            _ => NoContent());
    }

    [HttpPost("integracion/eventos/ranking-emitido")]
    public async Task<IActionResult> Registrar(Evento evento, CancellationToken ct)
    {
        if (evento.Tipo != "RankingEmitido" || evento.EventoId == Guid.Empty || evento.OcurridoEn == default ||
            !LeerId(evento.Contenido, "cicloId", out var ciclo) || !LeerId(evento.Contenido, "programaId", out var programa))
            return BadRequest();
        return await emision.RegistrarAsync(evento.EventoId, ciclo, programa, evento.OcurridoEn.ToUniversalTime(), ct)
            ? NoContent() : NotFound();
    }

    private static bool LeerId(JsonElement contenido, string nombre, out Guid id)
    {
        id = Guid.Empty;
        return contenido.ValueKind == JsonValueKind.Object && contenido.TryGetProperty(nombre, out var valor)
            && valor.ValueKind == JsonValueKind.String && valor.TryGetGuid(out id) && id != Guid.Empty;
    }

    public sealed record Reserva(Guid ProgramaId, IReadOnlyList<Guid>? Postulaciones);
    public sealed record Evento(Guid EventoId, string Tipo, DateTimeOffset OcurridoEn, JsonElement Contenido);
}
