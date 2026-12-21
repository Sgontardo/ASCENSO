using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
namespace Ascenso.GestionDeBecas.Infrastructure.Autorizacion;

internal class ConflictosDeInteresHttp
    : AutorizacionDeBecaHttp, IAccesoConsecuencias
{
    readonly HttpClient cliente;
    readonly IConfiguration config;

    public ConflictosDeInteresHttp(HttpClient cliente, IConfiguration config, string permiso = "EvaluarPermanencia") : base(cliente, permiso)
    {
        this.cliente = cliente;
        this.config = config;
    }

    public Task<Result> VerificarVisibilidadAsync(Guid actor, Guid programa, Guid persona, CancellationToken ct)
        => ConsultarAsync(actor, programa, persona, sensible: false, ct);

    private record Respuesta(bool? TieneConflicto);
    public async Task<Result<bool>> Conflicto(Guid actor, Guid persona, CancellationToken ct)
    {
        var error = new Error("Transitorio.Autorizacion", "No se pudo comprobar el conflicto de interés.");
        var baseUrl = config["AREA7_CONFLICTOS_URL"]?.TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var url) || url.Scheme is not ("https" or "http")) return error;
        try
        {
            var r = await cliente.GetFromJsonAsync<Respuesta>(
                $"{baseUrl}/conflictos-de-interes?declaranteId={actor}&postulanteId={persona}", ct);
            return r?.TieneConflicto is bool valor ? valor : error;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or OperationCanceledException or NotSupportedException)
        {
            return error;
        }
    }
}

internal sealed class AccesoARenovacionesHttp(HttpClient cliente, IConfiguration config)
    : ConflictosDeInteresHttp(cliente, config, "EvaluarRenovaciones"), Application.Renovaciones.IAccesoRenovaciones;

internal sealed class AccesoAPausasHttp(HttpClient cliente, IConfiguration config)
    : ConflictosDeInteresHttp(cliente, config, "EvaluarPausas"), Application.Pausas.IAccesoAPausas;
