using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

internal static class CredencialesDeServicio
{
    private static readonly ConcurrentDictionary<string, Entrada> Cache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Bloqueos = new(StringComparer.Ordinal);

    internal static void Invalidar(IConfiguration config, string prefijo, string? token)
    {
        var clave = ClaveCache(config, prefijo);
        if (clave is not null && Cache.TryGetValue(clave, out var actual) && actual.Token == token)
            Cache.TryRemove(new KeyValuePair<string, Entrada>(clave, actual));
    }

    internal static async Task<AuthenticationHeaderValue> ObtenerAsync(
        HttpClient cliente, IConfiguration config, string prefijo, CancellationToken ct)
    {
        var keycloak = config["KEYCLOAK_URL"];
        var realm = config["KEYCLOAK_REALM"];
        var id = config[$"{prefijo}_CLIENT_ID"];
        var secreto = config[$"{prefijo}_CLIENT_SECRET"];
        if (new[] { keycloak, realm, id, secreto }.Any(string.IsNullOrWhiteSpace))
            throw new HttpRequestException($"Falta la configuración de Keycloak o las credenciales de {prefijo}.");

        var clave = $"{keycloak!.TrimEnd('/')}|{realm!.Trim()}|{id!.Trim()}";
        var ahora = DateTimeOffset.UtcNow;
        if (Cache.TryGetValue(clave, out var entrada) && entrada.ExpiraEn > ahora)
            return new AuthenticationHeaderValue("Bearer", entrada.Token);

        var bloqueo = Bloqueos.GetOrAdd(clave, _ => new SemaphoreSlim(1, 1));
        await bloqueo.WaitAsync(ct);
        try
        {
            ahora = DateTimeOffset.UtcNow;
            if (Cache.TryGetValue(clave, out entrada) && entrada.ExpiraEn > ahora)
                return new AuthenticationHeaderValue("Bearer", entrada.Token);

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
                throw new HttpRequestException("Keycloak devolvió una respuesta de token inválida.");
            }

            if (string.IsNullOrWhiteSpace(token?.AccessToken))
                throw new HttpRequestException("Keycloak no devolvió el token de integración.");

            if (token.ExpiraEnSegundos is > 60)
                Cache[clave] = new Entrada(token.AccessToken, ahora.AddSeconds(token.ExpiraEnSegundos.Value - 60));
            else if (token.ExpiraEnSegundos is > 5)
                Cache[clave] = new Entrada(token.AccessToken, ahora.AddSeconds(Math.Max(1, token.ExpiraEnSegundos.Value / 2)));

            return new AuthenticationHeaderValue("Bearer", token.AccessToken);
        }
        finally
        {
            bloqueo.Release();
        }
    }

    private static string? ClaveCache(IConfiguration config, string prefijo)
    {
        var keycloak = config["KEYCLOAK_URL"];
        var realm = config["KEYCLOAK_REALM"];
        var id = config[$"{prefijo}_CLIENT_ID"];
        return new[] { keycloak, realm, id }.Any(string.IsNullOrWhiteSpace)
            ? null
            : $"{keycloak!.TrimEnd('/')}|{realm!.Trim()}|{id!.Trim()}";
    }

    private sealed record Entrada(string Token, DateTimeOffset ExpiraEn);

    private sealed record Token(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int? ExpiraEnSegundos = null);
}
