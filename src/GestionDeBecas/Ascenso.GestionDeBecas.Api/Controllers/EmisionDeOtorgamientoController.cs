using Ascenso.GestionDeBecas.Api.Seguridad;
using System.Security.Claims;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = "Coordinador,Direccion")]
[Route("api/seguimiento/programas/{programaId:guid}/ofertas")]
public sealed class EmisionDeOtorgamientoController(IServiceScopeFactory scopes, IConfiguration configuracion) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Emitir(Guid programaId, SolicitudDeEmisionEnLote solicitud, CancellationToken ct)
    {
        if (!EmisionDeEnsayo.EscritorHabilitado(configuracion))
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Escritura de Otorgamiento deshabilitada");

        var sujeto = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!ConfiguracionDeSeguridad.TieneSegundoFactor(User) || !Guid.TryParse(sujeto, out var actorId) || actorId == Guid.Empty)
            return Forbid();
        if (solicitud.PostulacionIds is null || solicitud.PostulacionIds.Count == 0
            || solicitud.PostulacionIds.Any(id => id == Guid.Empty))
            return BadRequest();

        var rol = User.IsInRole("Direccion") ? "Direccion" : "Coordinador";
        var resultados = new List<EmisionDesdeSeleccion>();
        foreach (var postulacion in solicitud.PostulacionIds.Distinct())
        {
            await using var scope = scopes.CreateAsyncScope();
            var emision = scope.ServiceProvider.GetRequiredService<EmisionDeEnsayo>();
            try
            {
                resultados.Add(await emision.EmitirSeleccionadaAsync(programaId, postulacion, actorId, rol, ct));
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
            {
                resultados.Add(new EmisionDesdeSeleccion(postulacion, false, null, null, null, "DependenciaNoDisponible"));
            }
        }

        var emitidas = resultados.Where(r => r.Emitida).ToArray();
        return Ok(new { totalEmitidas = emitidas.Length, emitidas, noEmitidas = resultados.Where(r => !r.Emitida).ToArray() });
    }

    public sealed record SolicitudDeEmisionEnLote(IReadOnlyList<Guid>? PostulacionIds);
}
