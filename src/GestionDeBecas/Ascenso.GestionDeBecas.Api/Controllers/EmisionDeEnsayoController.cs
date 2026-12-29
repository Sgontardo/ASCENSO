using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
[Route("internos/ensayo/otorgamiento/ofertas")]
public sealed class EmisionDeEnsayoController(EmisionDeEnsayo emision, IConfiguration configuracion,
    IWebHostEnvironment ambiente) : ControllerBase
{
    [HttpPut("{ofertaId:guid}")]
    public async Task<IActionResult> Emitir(Guid ofertaId, SolicitudDeEmision solicitud, CancellationToken ct)
    {
        if (!EnsayoAutorizado()) return NotFound();

        if (ofertaId == Guid.Empty || solicitud.ProgramaId == Guid.Empty || solicitud.PostulacionId == Guid.Empty
            || solicitud.PeriodoAcademicoId == Guid.Empty || !MontoValido(solicitud.Monto)
            || string.IsNullOrWhiteSpace(solicitud.CartaReferencia) || solicitud.CartaReferencia.Length > 1024)
            return BadRequest();

        if (solicitud.Publicacion is { } datos)
        {
            var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(sujeto, out var actorId) || actorId == Guid.Empty
                || datos.CicloId == Guid.Empty || datos.PostulanteId == Guid.Empty || datos.UniversidadId == Guid.Empty
                || datos.CarreraId == Guid.Empty || datos.DuracionEnPeriodos <= 0
                || datos.FechaLimiteDeRespuesta == default || datos.Origen is not ("Ranking" or "ListaDeEspera"))
                return BadRequest();
            solicitud = solicitud with
            {
                Publicacion = datos with { ActorId = actorId, RolEmisor = null, FechaLimiteDeRespuesta = datos.FechaLimiteDeRespuesta.ToUniversalTime() }
            };
        }

        try
        {
            var resultado = await emision.EjecutarAsync(ofertaId, solicitud, ct);
            return resultado is null ? Conflict() : Ok(resultado);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpPut("{ofertaExpiradaId:guid}/reemplazos/{ofertaId:guid}")]
    public Task<IActionResult> EmitirReemplazo(Guid ofertaExpiradaId, Guid ofertaId, SolicitudDeEmision solicitud,
        CancellationToken ct)
    {
        if (!EnsayoAutorizado()) return Task.FromResult<IActionResult>(NotFound());
        if (solicitud.Publicacion is not { Origen: "ListaDeEspera" } datos)
            return Task.FromResult<IActionResult>(BadRequest());

        return Emitir(ofertaId, solicitud with { Publicacion = datos with { OfertaExpiradaId = ofertaExpiradaId } }, ct);
    }

    [HttpPost("{ofertaId:guid}/aceptacion")]
    public Task<IActionResult> Aceptar(Guid ofertaId, AceptacionDeEnsayo solicitud, CancellationToken ct) =>
        Responder(ofertaId, solicitud.BecarioId, ct);

    [HttpPost("{ofertaId:guid}/vencimiento")]
    public Task<IActionResult> Vencer(Guid ofertaId, CancellationToken ct) => Responder(ofertaId, null, ct);

    private async Task<IActionResult> Responder(Guid ofertaId, Guid? becarioId, CancellationToken ct)
    {
        if (!EnsayoAutorizado()) return NotFound();
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (ofertaId == Guid.Empty || becarioId == Guid.Empty || !Guid.TryParse(sujeto, out var actorId)
            || actorId == Guid.Empty)
            return BadRequest();
        try
        {
            var resultado = await emision.ResponderAsync(ofertaId, actorId, becarioId, ct);
            return resultado is null ? Conflict() : Ok(resultado);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    public sealed record AceptacionDeEnsayo(Guid BecarioId);

    [HttpPut("~/internos/ensayo/otorgamiento/renovaciones/{renovacionId:guid}/reserva")]
    public async Task<IActionResult> ReservarRenovacion(Guid renovacionId, SolicitudDeReservaDeRenovacion solicitud,
        CancellationToken ct)
    {
        if (!EnsayoAutorizado()) return NotFound();
        if (renovacionId == Guid.Empty || solicitud.BecaId == Guid.Empty || solicitud.PeriodoAcademicoId == Guid.Empty
            || !MontoValido(solicitud.Monto))
            return BadRequest();
        try
        {
            var reservaId = await emision.ReservarRenovacionAsync(renovacionId, solicitud, ct);
            return reservaId is Guid id ? Ok(new { reservaId = id }) : Conflict();
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpDelete("{ofertaId:guid}")]
    public async Task<IActionResult> Revertir(Guid ofertaId, CancellationToken ct)
    {
        if (!EnsayoAutorizado()) return NotFound();
        return await RevertirEmision(ofertaId, ct);
    }

    [HttpDelete("~/internos/otorgamiento/ofertas/{ofertaId:guid}")]
    public async Task<IActionResult> RevertirOtorgamiento(Guid ofertaId, CancellationToken ct)
    {
        if (!EmisionDeEnsayo.EscritorHabilitado(configuracion)) return NotFound();
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sujeto, out var actor) || actor == Guid.Empty
            || !Guid.TryParse(configuracion["GESTION_BECAS_OTORGAMIENTO_ACTOR_ID"], out var autorizado)
            || actor != autorizado)
            return Forbid();
        return await RevertirEmision(ofertaId, ct);
    }

    private async Task<IActionResult> RevertirEmision(Guid ofertaId, CancellationToken ct)
    {
        try
        {
            var resultado = await emision.RevertirAsync(ofertaId, ct);
            if (resultado is null) return NotFound();
            return resultado.Estado == "Compensada" ? Ok(resultado) : Conflict(resultado);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private bool EnsayoAutorizado() => EmisionDeEnsayo.Habilitado(configuracion, ambiente)
        && configuracion["OTORGAMIENTO_ENSAYO_CLIENT_ID"] is { Length: > 0 } cliente
        && User.HasClaim("azp", cliente);

    private static bool MontoValido(decimal monto) =>
        monto > 0 && monto < 10_000_000_000_000_000m && decimal.Round(monto, 2) == monto;
}
