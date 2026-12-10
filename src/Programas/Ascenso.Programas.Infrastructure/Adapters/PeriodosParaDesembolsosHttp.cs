using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Adapters;

internal sealed class PeriodosParaDesembolsosHttp(HttpClient http, IConfiguration configuracion)
{
    public async Task<Guid> ObtenerIdAsync(string codigo, CancellationToken ct)
    {
        if (!Uri.TryCreate(configuracion["AREA7_CALENDARIO_URL"], UriKind.Absolute, out var baseUri)
            || baseUri.Scheme is not ("http" or "https") || baseUri.UserInfo.Length != 0)
            throw new HttpRequestException("Falta la URL del calendario para contabilizar el desembolso.");

        var periodo = await http.GetFromJsonAsync<Periodo>(
            $"{baseUri.AbsoluteUri.TrimEnd('/')}/api/calendario/periodos/por-codigo/{Uri.EscapeDataString(codigo)}", ct);
        return periodo is { Id: var id } && id != Guid.Empty ? id
            : throw new HttpRequestException("Calendario no devolvió un identificador de periodo.");
    }

    private sealed record Periodo(Guid Id);
}
