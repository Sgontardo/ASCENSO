using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

/// <summary>
/// Entrega con JWT de servicio los movimientos financieros a Programas y luego publica a los demás destinos (Área 6).
/// Un fallo transitorio de Programas (red, 5xx, 401/403, 408, 429) se propaga antes de tocar los demás destinos para que
/// el reintento del outbox no los duplique. Un rechazo permanente (otro 4xx) se registra y no bloquea a los demás.
/// </summary>
internal sealed class PublicadorParaProgramas(IPublicadorDeIntegracion general, IHttpClientFactory clientes,
    IConfiguration configuracion, Uri destino, ILogger<PublicadorParaProgramas> logger) : IPublicadorDeIntegracion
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

    /// <summary>Compara dos URL de receptor sin distinguir mayúsculas en esquema y host ni la barra final.</summary>
    internal static bool EsMismoDestino(Uri destino, Uri otro) =>
        string.Equals(destino.Scheme, otro.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(destino.Host, otro.Host, StringComparison.OrdinalIgnoreCase)
        && destino.Port == otro.Port
        && string.Equals(destino.AbsolutePath.TrimEnd('/'), otro.AbsolutePath.TrimEnd('/'), StringComparison.Ordinal);

    public async Task Publicar(OutboxFila mensaje, CancellationToken ct = default)
    {
        if (mensaje.TipoEvento is nameof(DesembolsoPagado) or nameof(DesembolsoDevuelto) ||
            mensaje.TipoEvento == nameof(DesembolsoCancelado) &&
            JsonSerializer.Deserialize<JsonElement>(mensaje.PayloadJson).TryGetProperty("causa", out var causa) &&
            causa.ValueKind == JsonValueKind.String && causa.GetString() == "PeriodoCerrado")
        {
            using var cliente = clientes.CreateClient(NombreCliente);
            cliente.DefaultRequestHeaders.Authorization = await ObtenerToken(cliente, ct);
            using var contenido = JsonDocument.Parse(mensaje.PayloadJson);
            using var respuesta = await cliente.PostAsJsonAsync(destino, new
            {
                eventoId = mensaje.Id,
                tipo = mensaje.TipoEvento,
                origen = "Ascenso.Desembolsos",
                ocurridoEn = mensaje.CreadoEn,
                contenido = contenido.RootElement
            }, ct);
            if (EsTransitorio(respuesta.StatusCode))
                respuesta.EnsureSuccessStatusCode();
            else if (!respuesta.IsSuccessStatusCode)
                logger.LogError("Programas rechazó {Tipo} {EventoId} con {Estado}; no se reintenta y se publica a los demás destinos",
                    mensaje.TipoEvento, mensaje.Id, (int)respuesta.StatusCode);
        }

        await general.Publicar(mensaje, ct);
    }

    private static bool EsTransitorio(HttpStatusCode estado) =>
        (int)estado >= 500 || estado is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;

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
