using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Infrastructure.Autorizacion;

public sealed class AutorizacionDeSuspensionHttp(HttpClient cliente) : IAutorizacionDeSuspension
{
    private sealed record Decision(bool Permitido);

    public async Task<Result> VerificarAsync(Guid coordinador, Guid programa, Guid persona, CancellationToken ct)
    {
        var fallo = new Error("Transitorio.Autorizacion", "No se pudo verificar la autorización de la suspensión.");
        if (cliente.BaseAddress is null)
            return fallo;
        try
        {
            using var respuesta = await cliente.PostAsJsonAsync("internos/autorizacion/decidir", new
            {
                usuarioId = coordinador, roles = new[] { "Coordinador" }, segundoFactor = true,
                permiso = "SuspenderBecas", programaId = programa, personaId = persona,
                sensible = true, servicio = "Ascenso.GestionDeBecas"
            }, ct);
            if (!respuesta.IsSuccessStatusCode)
                return fallo;
            var decision = await respuesta.Content.ReadFromJsonAsync<Decision>(ct);
            return decision?.Permitido == true ? Result.Exito() : Error.AccesoDenegado;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return fallo;
        }
    }
}
