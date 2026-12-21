using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

internal sealed class AutenticacionDeServicio(
    IHttpClientFactory clientes,
    IConfiguration configuracion,
    string destino = "CONVENIOS",
    bool opcional = false) : DelegatingHandler
{
    internal const string ClienteKeycloak = "KeycloakConvenios";
    private TokenVigente? _token;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage solicitud, CancellationToken cancellationToken)
    {
        if (opcional
            && (string.IsNullOrWhiteSpace(configuracion[$"POSTULACIONES_{destino}_CLIENT_ID"])
                || string.IsNullOrWhiteSpace(configuracion[$"POSTULACIONES_{destino}_CLIENT_SECRET"])))
            return await base.SendAsync(solicitud, cancellationToken);

        var token = Volatile.Read(ref _token);
        if (token is null || token.VenceEn <= DateTimeOffset.UtcNow)
            token = await SolicitarTokenAsync(cancellationToken);

        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Valor);
        var respuesta = await base.SendAsync(solicitud, cancellationToken);
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            Interlocked.CompareExchange(ref _token, null, token);

        return respuesta;
    }

    private async Task<TokenVigente> SolicitarTokenAsync(CancellationToken cancellationToken)
    {
        var clienteId = configuracion[$"POSTULACIONES_{destino}_CLIENT_ID"];
        var secreto = configuracion[$"POSTULACIONES_{destino}_CLIENT_SECRET"];
        if (string.IsNullOrWhiteSpace(clienteId) || string.IsNullOrWhiteSpace(secreto))
            throw new HttpRequestException($"Faltan las credenciales de servicio para consultar {destino}.");

        var autoridad = configuracion["KEYCLOAK_AUTHORITY"];
        if (string.IsNullOrWhiteSpace(autoridad))
        {
            var url = configuracion["KEYCLOAK_URL"];
            var realm = configuracion["KEYCLOAK_REALM"];
            url = string.IsNullOrWhiteSpace(url) ? "http://localhost:8080" : url.TrimEnd('/');
            realm = string.IsNullOrWhiteSpace(realm) ? "ascenso" : realm;
            autoridad = $"{url}/realms/{realm}";
        }

        if (!Uri.TryCreate(autoridad.TrimEnd('/') + "/protocol/openid-connect/token", UriKind.Absolute, out var endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new HttpRequestException("La autoridad de Keycloak para servicios no es válida.");
        }

        using var cliente = clientes.CreateClient(ClienteKeycloak);
        using var datos = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clienteId,
            ["client_secret"] = secreto
        });
        var solicitadoEn = DateTimeOffset.UtcNow;
        using var respuesta = await cliente.PostAsync(endpoint, datos, cancellationToken);
        respuesta.EnsureSuccessStatusCode();

        TokenKeycloak? token;
        try
        {
            token = await respuesta.Content.ReadFromJsonAsync<TokenKeycloak>(cancellationToken: cancellationToken);
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException("Keycloak devolvió una respuesta de token inválida.", ex);
        }

        if (string.IsNullOrWhiteSpace(token?.AccessToken))
            throw new HttpRequestException("Keycloak no devolvió un token de servicio.");

        var vigente = new TokenVigente(token.AccessToken, solicitadoEn.AddSeconds(Math.Max(0, token.ExpiresIn - 30L)));
        Volatile.Write(ref _token, vigente);
        return vigente;
    }

    private sealed record TokenVigente(string Valor, DateTimeOffset VenceEn);

    private sealed record TokenKeycloak(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
