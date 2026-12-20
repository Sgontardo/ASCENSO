using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Infrastructure.Autorizacion;

public sealed class AutorizacionDeSuspensionHttp(HttpClient cliente)
    : AutorizacionDeBecaHttp(cliente, "SuspenderBecas"), IAutorizacionDeSuspension;

public sealed class AutorizacionDeRevocacionHttp(HttpClient cliente)
    : AutorizacionDeBecaHttp(cliente, "RevocarBecas"), IAutorizacionDeRevocacion;

public abstract class AutorizacionDeBecaHttp(HttpClient cliente, string permiso)
{
    private sealed record Decision(bool Permitido);

    public Task<Result> VerificarAsync(Guid coordinador, Guid programa, Guid persona, CancellationToken ct)
        => ConsultarAsync(coordinador, programa, persona, sensible: true, ct);

    protected async Task<Result> ConsultarAsync(Guid coordinador, Guid programa, Guid persona, bool sensible, CancellationToken ct)
    {
        var fallo = new Error("Transitorio.Autorizacion", "No se pudo verificar la autorización sobre la beca.");
        if (cliente.BaseAddress is null)
            return fallo;
        try
        {
            using var respuesta = await cliente.PostAsJsonAsync("internos/autorizacion/decidir", new
            {
                usuarioId = coordinador, roles = new[] { "Coordinador" }, segundoFactor = true,
                permiso, programaId = programa, personaId = persona,
                sensible, servicio = "Ascenso.GestionDeBecas"
            }, ct);
            if (!respuesta.IsSuccessStatusCode)
                return fallo;
            var decision = await respuesta.Content.ReadFromJsonAsync<Decision>(ct);
            return decision?.Permitido == true ? Result.Exito() : Error.AccesoDenegado;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return fallo;
        }
    }
}
