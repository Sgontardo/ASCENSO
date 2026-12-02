using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Infrastructure.Postulaciones;

internal sealed class CoordinacionDeEmisionHttp(HttpClient http) : ICoordinacionDeEmision
{
    public async Task<Result> ReservarAsync(Guid programa, Guid ciclo, IReadOnlyList<Guid> postulaciones, CancellationToken ct)
    {
        try
        {
            using var respuesta = await http.PostAsJsonAsync($"ciclos/{ciclo}/ranking/reserva-de-emision",
                new { programaId = programa, postulaciones }, ct);
            if (respuesta.IsSuccessStatusCode) return Result.Exito();
            if (respuesta.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity)
            {
                var error = await respuesta.Content.ReadFromJsonAsync<ErrorDelArea1>(cancellationToken: ct);
                return Result.Fallo(new Error("Concurrencia.EmisionNoDisponible", error?.Mensaje ??
                    "Postulaciones no confirmó la emisión del ranking."));
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is (HttpRequestException or OperationCanceledException or JsonException))
        {
            return NoDisponible();
        }
        return NoDisponible();
    }

    private static Result NoDisponible() => Result.Fallo(new Error("Integracion.PostulacionesNoDisponible",
        "No se pudo coordinar la emisión con Postulaciones. Intenta nuevamente."));

    private sealed record ErrorDelArea1(string Mensaje);
}

internal sealed class CoordinacionDeEmisionSimulada : ICoordinacionDeEmision
{
    public Task<Result> ReservarAsync(Guid programa, Guid ciclo, IReadOnlyList<Guid> postulaciones, CancellationToken ct) =>
        Task.FromResult(Result.Exito());
}
