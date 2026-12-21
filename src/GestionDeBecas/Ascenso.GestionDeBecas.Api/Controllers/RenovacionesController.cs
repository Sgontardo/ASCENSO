using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/seguimiento/becas/{becaId:guid}/renovaciones")]
public sealed class RenovacionesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Becario")]
    public async Task<IActionResult> Obtener(Guid becaId, CancellationToken ct)
    {
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sujeto, out var titular) || titular == Guid.Empty)
            return Forbid();

        return ResultadoHttp.De(await sender.Send(new ObtenerRenovacionesDelTitular(becaId, titular), ct));
    }

    [HttpPost]
    [Authorize(Roles = "Becario")]
    public Task<IActionResult> Solicitar(Guid becaId, CancellationToken ct) =>
        Ejecutar(actor => new SolicitarRenovacion(becaId, actor), ct);

    [HttpGet("~/api/seguimiento/renovaciones")]
    [Authorize(Roles = "Coordinador")]
    public async Task<IActionResult> Bandeja(CancellationToken ct)
    {
        if (!ConfiguracionDeSeguridad.TieneSegundoFactor(User) ||
            !Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)
            || actor == Guid.Empty) return Forbid();
        return ResultadoHttp.De(await sender.Send(new RenovacionesPorEvaluar(actor),ct));
    }

    public record Rechazo(string? Motivo);

    [HttpPost("{renovacionId:guid}/rechazar")]
    [Authorize(Roles = "Coordinador")]
    public Task<IActionResult> Rechazar(Guid becaId, Guid renovacionId, Rechazo datos, CancellationToken ct) =>
        ConfiguracionDeSeguridad.TieneSegundoFactor(User)
            ? Ejecutar(actor => new RechazarRenovacion(becaId, renovacionId, actor, datos.Motivo), ct)
            : Task.FromResult<IActionResult>(Forbid());

    [HttpPost("{renovacionId:guid}/aprobar")]
    [Authorize(Roles = "Coordinador")]
    public Task<IActionResult> Aprobar(Guid becaId, Guid renovacionId, CancellationToken ct) =>
        ConfiguracionDeSeguridad.TieneSegundoFactor(User)
            ? Ejecutar(actor => new AprobarRenovacion(becaId, renovacionId, actor), ct)
            : Task.FromResult<IActionResult>(Forbid());

    private async Task<IActionResult> Ejecutar(Func<Guid, IRequest<Domain.Comun.Result<RenovacionDto>>> crear, CancellationToken ct)
    {
        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sujeto, out var actor) || actor == Guid.Empty)
            return Forbid();

        try
        {
            var comando = crear(actor);
            var resultado = await sender.Send(comando, ct);
            if (resultado.EsExito && comando is AprobarRenovacion && resultado.Valor.Estado != "Aprobada")
            {
                var r = resultado.Valor;
                if (r.EnCurso) return Accepted(new { codigo = "Renovacion.ReservaEnCurso", mensaje = "La reserva está en curso.", r.ResultadoDeReserva });
                return Conflict(new { codigo = "Renovacion.PresupuestoInsuficiente", montoSolicitado = r.Monto, r.Disponible });
            }
            return resultado.EsExito && resultado.Valor.Duplicada ? Conflict(resultado.Valor) : ResultadoHttp.De(resultado);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }
}

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("internos/renovaciones/{becaId:guid}/contexto")]
[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]
public sealed class ContextosDeRenovacionController(ContextosDeRenovacion contextos, IConfiguration configuracion) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> Registrar(Guid becaId, DatosParaRenovacion datos, CancellationToken ct)
    {
        if (configuracion["GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID"] is not { Length: > 0 } cliente
            || !User.HasClaim("azp", cliente))
            return Forbid();

        return await contextos.RegistrarAsync(becaId, datos, ct) ? NoContent() : Conflict();
    }
}
