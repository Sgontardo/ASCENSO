using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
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
    internal static async Task<AuthenticationHeaderValue> ObtenerAsync(HttpClient cliente, IConfiguration config, CancellationToken ct)
    {
        var keycloak = config["KEYCLOAK_URL"];
        var realm = config["KEYCLOAK_REALM"];
        var id = config["PROGRAMAS_POSTULACIONES_CLIENT_ID"];
        var secreto = config["PROGRAMAS_POSTULACIONES_CLIENT_SECRET"];
        if (new[] { keycloak, realm, id, secreto }.Any(string.IsNullOrWhiteSpace))
            throw new HttpRequestException("Faltan las credenciales de Programas para Postulaciones.");
        using var credenciales = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials", ["client_id"] = id!, ["client_secret"] = secreto!
        });
        using var respuesta = await cliente.PostAsync(
            $"{keycloak!.TrimEnd('/')}/realms/{Uri.EscapeDataString(realm!)}/protocol/openid-connect/token", credenciales, ct);
        respuesta.EnsureSuccessStatusCode();
        var token = await respuesta.Content.ReadFromJsonAsync<Token>(ct);
        return !string.IsNullOrWhiteSpace(token?.AccessToken) ? new("Bearer", token.AccessToken)
            : throw new HttpRequestException("Keycloak no devolvió el token de Programas.");
    }

    private sealed record Token([property: JsonPropertyName("access_token")] string AccessToken);
}
