using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>
/// Resuelve en Calendario (Área 7) el identificador del periodo académico de un desembolso. Devuelve <c>null</c> si el
/// código no existe (fallo permanente, va a conciliación); cualquier otro fallo se propaga para que el emisor reintente.
/// </summary>
internal sealed class PeriodosParaDesembolsosHttp(HttpClient http, IConfiguration configuracion)
{
    public async Task<Guid?> ObtenerIdAsync(string codigo, CancellationToken ct)
    {
        if (!Uri.TryCreate(configuracion["AREA7_CALENDARIO_URL"], UriKind.Absolute, out var baseUri)
            || baseUri.Scheme is not ("http" or "https") || baseUri.UserInfo.Length != 0)
            throw new HttpRequestException("Falta la URL del calendario para contabilizar el desembolso.");

        using var respuesta = await http.GetAsync(
            $"{baseUri.AbsoluteUri.TrimEnd('/')}/api/calendario/periodos/por-codigo/{Uri.EscapeDataString(codigo)}", ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;
        respuesta.EnsureSuccessStatusCode();
        var periodo = await respuesta.Content.ReadFromJsonAsync<Periodo>(ct);
        return periodo is { Id: var id } && id != Guid.Empty ? id
            : throw new HttpRequestException("Calendario no devolvió un identificador de periodo.");
    }

    private sealed record Periodo(Guid Id);
}
