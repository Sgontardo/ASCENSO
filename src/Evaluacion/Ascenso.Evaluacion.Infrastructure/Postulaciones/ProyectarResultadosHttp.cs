using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;

namespace Ascenso.Evaluacion.Infrastructure.Postulaciones;

internal sealed class ProyectarResultadosHttp(HttpClient http) : IManejadorDeEvento<RankingEmitido>,
    IManejadorDeEvento<PostulacionRechazada>
{
    public Task<Result> Manejar(RankingEmitido evento, CancellationToken ct) =>
        EnviarAsync("integracion/eventos/ranking-emitido", evento, evento, ct);

    public Task<Result> Manejar(PostulacionRechazada evento, CancellationToken ct) =>
        EnviarAsync("integracion/eventos/resultados-postulacion", evento,
            new { evento.CicloId, evento.ProgramaId, evento.PostulacionId, evento.PostulanteId }, ct);

    private async Task<Result> EnviarAsync(string ruta, IEventoDeDominio evento, object datos, CancellationToken ct)
    {
        var contenido = JsonSerializer.SerializeToElement(datos, datos.GetType(), SerializadorDeEventos.Opciones);
        using var respuesta = await http.PostAsJsonAsync(ruta, new
        {
            evento.EventoId, tipo = SerializadorDeEventos.NombreDe(evento.GetType()), evento.OcurridoEn, contenido
        }, ct);
        respuesta.EnsureSuccessStatusCode();
        return Result.Exito();
    }
}
