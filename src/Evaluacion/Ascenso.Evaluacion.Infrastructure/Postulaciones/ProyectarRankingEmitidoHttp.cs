using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;

namespace Ascenso.Evaluacion.Infrastructure.Postulaciones;

internal sealed class ProyectarRankingEmitidoHttp(HttpClient http) : IManejadorDeEvento<RankingEmitido>
{
    public async Task<Result> Manejar(RankingEmitido evento, CancellationToken ct)
    {
        var contenido = JsonSerializer.SerializeToElement(evento, SerializadorDeEventos.Opciones);
        using var respuesta = await http.PostAsJsonAsync("integracion/eventos/ranking-emitido", new
        {
            evento.EventoId, tipo = SerializadorDeEventos.NombreDe(evento.GetType()), evento.OcurridoEn, contenido
        }, ct);
        respuesta.EnsureSuccessStatusCode();
        return Result.Exito();
    }
}
