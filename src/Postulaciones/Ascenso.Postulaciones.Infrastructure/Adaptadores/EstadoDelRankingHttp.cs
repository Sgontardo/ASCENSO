using System.Net.Http.Json;
using Ascenso.Postulaciones.Application.Documentos;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

internal sealed class EstadoDelRankingHttp(HttpClient http) : IRankingEmitido
{
    public async Task<bool> ConsultarAsync(Guid ciclo, CancellationToken ct)
    {
        if (http.BaseAddress is null) throw new HttpRequestException("Falta configurar AREA2_RANKING_URL.");
        return await http.GetFromJsonAsync<bool>($"ciclos/{ciclo}/ranking/emitido", ct);
    }
}
