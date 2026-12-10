using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

internal sealed class PublicadorParaProgramas(IPublicadorDeIntegracion general, IHttpClientFactory clientes,
    IConfiguration configuracion, Uri destino) : IPublicadorDeIntegracion
{
    internal const string NombreCliente = "EventosDeDesembolsosParaProgramas";
    private const string ClaveDestino = "DESEMBOLSOS_PROGRAMAS_EVENTOS_URL";

    internal static Uri? DestinoDesde(IConfiguration configuracion)
    {
        var valor = configuracion[ClaveDestino];
        if (string.IsNullOrWhiteSpace(valor)) return null;
        if (!Uri.TryCreate(valor, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")
            || uri.UserInfo.Length != 0)
            throw new InvalidOperationException($"{ClaveDestino} debe ser una URL HTTP o HTTPS sin credenciales.");
        return uri;
    }

    public async Task Publicar(OutboxFila mensaje, CancellationToken ct = default)
    {
        if (mensaje.TipoEvento is nameof(DesembolsoPagado) or nameof(DesembolsoDevuelto))
        {
            using var cliente = clientes.CreateClient(NombreCliente);
            cliente.DefaultRequestHeaders.Authorization = await ObtenerToken(cliente, ct);
            await new PublicadorDeIntegracionHttp(cliente, [destino]).Publicar(mensaje, ct);
        }

        await general.Publicar(mensaje, ct);
    }

    private async Task<AuthenticationHeaderValue> ObtenerToken(HttpClient cliente, CancellationToken ct)
    {
        var url = configuracion["KEYCLOAK_URL"];
        var realm = configuracion["KEYCLOAK_REALM"] ?? "ascenso";
        var id = configuracion["DESEMBOLSOS_PROGRAMAS_CLIENT_ID"];
        var secreto = configuracion["DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET"];
        if (!Uri.TryCreate(url, UriKind.Absolute, out var autoridad) || autoridad.Scheme is not ("https" or "http")
            || autoridad.UserInfo.Length != 0 || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secreto))
            throw new HttpRequestException("Falta configurar la cuenta de servicio de Desembolsos para Programas.");

        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials", ["client_id"] = id, ["client_secret"] = secreto
        });
        using var respuesta = await cliente.PostAsync(
            $"{autoridad.AbsoluteUri.TrimEnd('/')}/realms/{Uri.EscapeDataString(realm)}/protocol/openid-connect/token",
            formulario, ct);
        respuesta.EnsureSuccessStatusCode();
        var token = await respuesta.Content.ReadFromJsonAsync<Token>(ct);
        return token is { Valor.Length: > 0 } ? new("Bearer", token.Valor)
            : throw new HttpRequestException("Keycloak no devolvió un JWT de servicio para Programas.");
    }

    private sealed record Token([property: JsonPropertyName("access_token")] string Valor);
}
