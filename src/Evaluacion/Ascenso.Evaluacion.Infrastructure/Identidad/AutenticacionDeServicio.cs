using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Identidad;

/// <summary>
/// OAuth2 <c>client_credentials</c> servicio a servicio contra Keycloak (RF-37): comparte la obtención del token
/// entre los adaptadores de salida del Área 2. La autoridad se toma de <c>KEYCLOAK_AUTHORITY</c> o, en su defecto,
/// de <c>KEYCLOAK_URL</c> y <c>KEYCLOAK_REALM</c>. Las credenciales viven por prefijo de configuración
/// (<c>{prefijo}_CLIENT_ID</c> y <c>{prefijo}_CLIENT_SECRET</c>) y nunca se registran en logs ni mensajes de error.
/// </summary>
internal static class AutenticacionDeServicio
{
    /// <summary>Nombre del cliente HTTP interno de identidad; registrado sin seguir redirecciones.</summary>
    internal const string ClienteIdentidad = "IdentidadDeServicio";

    /// <summary>Prefijo de las credenciales de Evaluación hacia Postulaciones (Área 1).</summary>
    internal const string PrefijoServicioPostulaciones = "EVALUACION_POSTULACIONES";

    /// <summary>Prefijo de las credenciales de Evaluación hacia Programas (Área 3).</summary>
    internal const string PrefijoServicioProgramas = "EVALUACION_PROGRAMAS";

    /// <summary>Prefijo de las credenciales de Evaluación hacia Administración (Área 7).</summary>
    internal const string PrefijoServicioAdministracion = "EVALUACION_ADMINISTRACION";

    /// <summary>Prefijo de las credenciales de Evaluación hacia eventos internos (<c>POST /internos/eventos</c>).</summary>
    internal const string PrefijoServicioEventos = "EVALUACION_EVENTOS";

    /// <summary>Hay credenciales completas para el servicio indicado.</summary>
    internal static bool TieneCredenciales(IConfiguration configuracion, string prefijo) =>
        !string.IsNullOrWhiteSpace(configuracion[$"{prefijo}_CLIENT_ID"])
        && !string.IsNullOrWhiteSpace(configuracion[$"{prefijo}_CLIENT_SECRET"]);

    /// <summary>
    /// Obtiene un token <c>client_credentials</c> para el servicio y lo devuelve listo para el encabezado
    /// <c>Authorization</c>. Lanza <see cref="HttpRequestException"/> si falta configuración, Keycloak rechaza la
    /// credencial o no devuelve un token; el mensaje nunca incluye el secreto.
    /// </summary>
    internal static async Task<AuthenticationHeaderValue> ObtenerAsync(
        IHttpClientFactory clientes,
        IConfiguration configuracion,
        string prefijo,
        string servicio,
        CancellationToken ct)
    {
        var autoridad = configuracion["KEYCLOAK_AUTHORITY"];
        if (string.IsNullOrWhiteSpace(autoridad) && configuracion["KEYCLOAK_URL"] is { Length: > 0 } url)
            autoridad = $"{url.TrimEnd('/')}/realms/{configuracion["KEYCLOAK_REALM"] ?? "ascenso"}";
        var clienteId = configuracion[$"{prefijo}_CLIENT_ID"];
        var secreto = configuracion[$"{prefijo}_CLIENT_SECRET"];
        if (!Uri.TryCreate(autoridad, UriKind.Absolute, out var realm) ||
            (realm.Scheme != "http" && realm.Scheme != "https") ||
            string.IsNullOrWhiteSpace(clienteId) || string.IsNullOrWhiteSpace(secreto))
            throw new HttpRequestException(
                $"Falta configurar la identidad de servicio de Evaluación para {servicio}.");

        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials", ["client_id"] = clienteId, ["client_secret"] = secreto
        });
        using var identidad = clientes.CreateClient(ClienteIdentidad);
        using var respuesta = await identidad.PostAsync(
            realm.AbsoluteUri.TrimEnd('/') + "/protocol/openid-connect/token", formulario, ct);
        respuesta.EnsureSuccessStatusCode();

        Token? token;
        try
        {
            token = await respuesta.Content.ReadFromJsonAsync<Token>(cancellationToken: ct);
        }
        catch (JsonException)
        {
            throw new HttpRequestException($"Keycloak devolvió una respuesta de token inválida para {servicio}.");
        }

        return !string.IsNullOrWhiteSpace(token?.AccessToken)
            ? new AuthenticationHeaderValue("Bearer", token.AccessToken)
            : throw new HttpRequestException($"Keycloak no devolvió un token de servicio para {servicio}.");
    }

    private sealed record Token([property: JsonPropertyName("access_token")] string AccessToken);
}

/// <summary>
/// <see cref="DelegatingHandler"/> que adjunta el JWT <c>client_credentials</c> del servicio configurado a cada
/// solicitud saliente (RF-37). Si el token no puede obtenerse, la excepción impide la llamada al receptor.
/// </summary>
internal sealed class AutenticacionDeServicioHandler : DelegatingHandler
{
    private readonly IHttpClientFactory _clientes;
    private readonly IConfiguration _configuracion;
    private readonly string _prefijo;
    private readonly string _servicio;

    public AutenticacionDeServicioHandler(
        IHttpClientFactory clientes, IConfiguration configuracion, string prefijo, string servicio)
    {
        _clientes = clientes;
        _configuracion = configuracion;
        _prefijo = prefijo;
        _servicio = servicio;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage solicitud, CancellationToken ct)
    {
        solicitud.Headers.Authorization = await AutenticacionDeServicio.ObtenerAsync(
            _clientes, _configuracion, _prefijo, _servicio, ct);
        return await base.SendAsync(solicitud, ct);
    }
}
