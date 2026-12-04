using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Postulaciones;

internal sealed class AutenticacionDePostulaciones(IHttpClientFactory clientes, IConfiguration configuracion) : DelegatingHandler
{
    internal const string ClienteIdentidad = "IdentidadParaPostulaciones";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
    {
        var autoridad = configuracion["KEYCLOAK_AUTHORITY"];
        if (string.IsNullOrWhiteSpace(autoridad) && configuracion["KEYCLOAK_URL"] is { Length: > 0 } url)
            autoridad = $"{url.TrimEnd('/')}/realms/{configuracion["KEYCLOAK_REALM"] ?? "ascenso"}";
        var clienteId = configuracion["EVALUACION_POSTULACIONES_CLIENT_ID"];
        var secreto = configuracion["EVALUACION_POSTULACIONES_CLIENT_SECRET"];
        if (!Uri.TryCreate(autoridad, UriKind.Absolute, out var realm) ||
            (realm.Scheme != "http" && realm.Scheme != "https") ||
            string.IsNullOrWhiteSpace(clienteId) || string.IsNullOrWhiteSpace(secreto))
            throw new HttpRequestException("Falta configurar la identidad de servicio de Evaluación para Postulaciones.");

        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials", ["client_id"] = clienteId, ["client_secret"] = secreto
        });
        using var identidad = clientes.CreateClient(ClienteIdentidad);
        using var respuesta = await identidad.PostAsync(
            realm.AbsoluteUri.TrimEnd('/') + "/protocol/openid-connect/token", formulario, ct);
        respuesta.EnsureSuccessStatusCode();
        var token = await respuesta.Content.ReadFromJsonAsync<Token>(cancellationToken: ct);
        if (string.IsNullOrWhiteSpace(token?.AccessToken))
            throw new HttpRequestException("Identidad no devolvió un token de servicio para Postulaciones.");
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return await base.SendAsync(solicitud, ct);
    }

    private sealed record Token([property: JsonPropertyName("access_token")] string AccessToken);
}
