using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

internal static class CredencialesDeServicio
{
    internal static async Task<AuthenticationHeaderValue> ObtenerAsync(
        HttpClient cliente, IConfiguration config, string prefijo, CancellationToken ct)
    {
        var keycloak = config["KEYCLOAK_URL"];
        var realm = config["KEYCLOAK_REALM"];
        var id = config[$"{prefijo}_CLIENT_ID"];
        var secreto = config[$"{prefijo}_CLIENT_SECRET"];
        if (new[] { keycloak, realm, id, secreto }.Any(string.IsNullOrWhiteSpace))
            throw new HttpRequestException($"Falta la configuraciÃ³n de Keycloak o las credenciales de {prefijo}.");

        using var credenciales = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials", ["client_id"] = id!, ["client_secret"] = secreto!
        });
        using var respuesta = await cliente.PostAsync(
            $"{keycloak!.TrimEnd('/')}/realms/{Uri.EscapeDataString(realm!)}/protocol/openid-connect/token", credenciales, ct);
        respuesta.EnsureSuccessStatusCode();

        Token? token;
        try
        {
            token = await respuesta.Content.ReadFromJsonAsync<Token>(ct);
        }
        catch (JsonException)
        {
            throw new HttpRequestException("Keycloak devolviÃ³ una respuesta de token invÃ¡lida.");
        }

        return !string.IsNullOrWhiteSpace(token?.AccessToken) ? new("Bearer", token.AccessToken)
            : throw new HttpRequestException("Keycloak no devolviÃ³ el token de integración.");
    }

    private sealed record Token([property: JsonPropertyName("access_token")] string AccessToken);
}
