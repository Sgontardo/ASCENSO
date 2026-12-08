using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Domain.Shared;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Adapters;

internal sealed class PostulacionesParaOtorgamientoHttp(IHttpClientFactory clientes, IConfiguration configuracion)
    : IPostulacionesParaOtorgamiento
{
    public const string NombreCliente = "CondicionesDeOtorgamiento";

    private static readonly Error NoDisponible = new("Otorgamiento.ServicioDePostulacionesNoDisponible",
        "No fue posible consultar los datos de otorgamiento en el servicio de Postulaciones.");

    public async Task<Result<DatosParaOtorgamiento>> ObtenerAsync(Guid cicloId, CancellationToken ct)
    {
        var prefijoDeCiclos = configuracion["AREA1_CICLOS_URL"];
        var prefijoDePostulaciones = configuracion["AREA1_POSTULACIONES_URL"];
        if (string.IsNullOrWhiteSpace(prefijoDeCiclos) || string.IsNullOrWhiteSpace(prefijoDePostulaciones))
            return Result.Failure<DatosParaOtorgamiento>(NoDisponible);

        try
        {
            using var cliente = clientes.CreateClient(NombreCliente);
            cliente.DefaultRequestHeaders.Authorization = await CredencialesParaPostulaciones.ObtenerAsync(cliente, configuracion, ct);
            using var respuestaCiclo = await cliente.GetAsync($"{prefijoDeCiclos!.TrimEnd('/')}/ciclos/{cicloId}", ct);
            if (respuestaCiclo.StatusCode == HttpStatusCode.NotFound)
                return Result.Failure<DatosParaOtorgamiento>(new Error("Otorgamiento.CicloNoEncontrado",
                    "No se encontró el ciclo de postulación."));
            respuestaCiclo.EnsureSuccessStatusCode();
            var ciclo = await respuestaCiclo.Content.ReadFromJsonAsync<CicloParaOtorgamiento>(ct);
            if (ciclo is null || ciclo.Id != cicloId || ciclo.ProgramaId == Guid.Empty
                || ciclo.PeriodoAcademicoId == Guid.Empty || ciclo.Cupo <= 0)
                return Result.Failure<DatosParaOtorgamiento>(NoDisponible);

            var postulaciones = await cliente.GetFromJsonAsync<PostulacionParaOtorgamiento[]>(
                $"{prefijoDePostulaciones!.TrimEnd('/')}/ciclos/{cicloId}/postulaciones?estado=EnEvaluacion", ct);
            return postulaciones is null || postulaciones.Any(p => p is null)
                ? Result.Failure<DatosParaOtorgamiento>(NoDisponible)
                : Result.Success(new DatosParaOtorgamiento(ciclo, postulaciones));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException
            || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return Result.Failure<DatosParaOtorgamiento>(NoDisponible);
        }
    }

}

internal static class CredencialesParaPostulaciones
{
    internal static Task<AuthenticationHeaderValue> ObtenerAsync(HttpClient cliente, IConfiguration config, CancellationToken ct)
        => CredencialesDeServicio.ObtenerAsync(cliente, config, "PROGRAMAS_POSTULACIONES", ct);
}
