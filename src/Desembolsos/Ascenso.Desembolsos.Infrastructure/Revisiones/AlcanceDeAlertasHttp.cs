using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Revisiones;

internal sealed class AlcanceDeAlertasHttp(HttpClient http, IConfiguration config) : IAlcanceDeAlertasDeRevision
{
    public async Task<Result<IReadOnlyCollection<Guid>>> Obtener(UsuarioId usuario, CancellationToken ct)
    {
        var fallo = new Error("Transitorio.Autorizacion", "No se pudo verificar el alcance del coordinador.");
        if (!Uri.TryCreate(config["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var baseUri))
            return fallo;

        try
        {
            var contexto = await http.GetFromJsonAsync<Contexto>(
                $"{baseUri.AbsoluteUri.TrimEnd('/')}/internos/autorizacion/contexto/{usuario.Valor}?roles=Coordinador", ct);
            if (contexto is null || contexto.UsuarioId != usuario.Valor)
                return fallo;
            if (!contexto.Activo || contexto.Tipo != "Coordinador")
                return Error.AccesoDenegado;
            return Result.Exito<IReadOnlyCollection<Guid>>(contexto.Programas ?? []);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return fallo;
        }
    }

    private sealed record Contexto(Guid UsuarioId, bool Activo, string? Tipo, Guid[]? Programas);
}
