using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Ascenso.Comunicaciones.Infrastructure.Seguridad;

public static class AutenticacionDeServicioExtensions
{
    public static IServiceCollection AgregarProveedorDeTokenDeServicio(
        this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente, http => http.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.TryAddSingleton(sp => new ProveedorDeTokenDeServicio(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetService<IConfiguration>() ?? configuracion));
        return services;
    }
}

/// <summary>
/// Obtiene y cachea JWT de servicio (OAuth2 client_credentials) desde Keycloak por client_id,
/// renovando con margen de seguridad antes de su expiración (patrón del Área 4).
/// </summary>
public sealed class ProveedorDeTokenDeServicio : IDisposable
{
    public const string NombreCliente = "KeycloakTokenDeServicio";

    private readonly IHttpClientFactory _clientes;
    private readonly IConfiguration _configuracion;
    private readonly ConcurrentDictionary<string, Entrada> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _bloqueos = new(StringComparer.Ordinal);

    public ProveedorDeTokenDeServicio(IHttpClientFactory clientes, IConfiguration configuracion)
    {
        _clientes = clientes;
        _configuracion = configuracion;
    }

    // Una respuesta tardía no debe desalojar un token ya renovado por otra petición.
    public void Invalidar(string? clientId, string? token)
    {
        if (clientId is not null && _cache.TryGetValue(clientId, out var actual) && actual.Token == token)
            _cache.TryRemove(new KeyValuePair<string, Entrada>(clientId, actual));
    }

    public async Task<AuthenticationHeaderValue> ObtenerAsync(string clientId, string clientSecret, CancellationToken ct)
    {
        var ahora = DateTimeOffset.UtcNow;
        if (_cache.TryGetValue(clientId, out var entrada) && entrada.ExpiraEn > ahora)
            return new AuthenticationHeaderValue("Bearer", entrada.Token);

        var bloqueo = _bloqueos.GetOrAdd(clientId, _ => new SemaphoreSlim(1, 1));
        await bloqueo.WaitAsync(ct);
        try
        {
            ahora = DateTimeOffset.UtcNow;
            if (_cache.TryGetValue(clientId, out entrada) && entrada.ExpiraEn > ahora)
                return new AuthenticationHeaderValue("Bearer", entrada.Token);

            var url = _configuracion["KEYCLOAK_URL"];
            var realm = _configuracion["KEYCLOAK_REALM"] ?? "ascenso";
            if (!Uri.TryCreate(url, UriKind.Absolute, out var autoridad)
                || autoridad.Scheme is not ("https" or "http")
                || autoridad.UserInfo.Length != 0
                || string.IsNullOrWhiteSpace(clientId)
                || string.IsNullOrWhiteSpace(clientSecret))
            {
                throw new HttpRequestException($"Falta configurar la cuenta de servicio '{clientId}' en Keycloak.");
            }

            using var cliente = _clientes.CreateClient(NombreCliente);
            using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret
            });
            using var respuesta = await cliente.PostAsync(
                $"{autoridad.AbsoluteUri.TrimEnd('/')}/realms/{Uri.EscapeDataString(realm)}/protocol/openid-connect/token",
                formulario, ct);
            respuesta.EnsureSuccessStatusCode();

            var dto = await respuesta.Content.ReadFromJsonAsync<RespuestaToken>(ct);
            if (dto is not { Valor.Length: > 0 })
                throw new HttpRequestException($"Keycloak no devolvió un JWT de servicio para '{clientId}'.");

            if (dto.ExpiraEnSegundos is > 60)
                _cache[clientId] = new Entrada(dto.Valor, ahora.AddSeconds(dto.ExpiraEnSegundos.Value - 60));
            else if (dto.ExpiraEnSegundos is > 5)
                _cache[clientId] = new Entrada(dto.Valor, ahora.AddSeconds(Math.Max(1, dto.ExpiraEnSegundos.Value / 2)));

            return new AuthenticationHeaderValue("Bearer", dto.Valor);
        }
        finally
        {
            bloqueo.Release();
        }
    }

    public void Dispose()
    {
        foreach (var bloqueo in _bloqueos.Values)
            bloqueo.Dispose();
    }

    private sealed record Entrada(string Token, DateTimeOffset ExpiraEn);
    private sealed record RespuestaToken(
        [property: JsonPropertyName("access_token")] string Valor,
        [property: JsonPropertyName("expires_in")] int? ExpiraEnSegundos);
}

/// <summary>
/// Adjunta el JWT de servicio M2M cuando están configurados el client_id y el client_secret; ante un 401 invalida
/// el token cacheado. Si faltan las credenciales, en Development deja pasar sin cabecera (compatibilidad local
/// hasta el Change 15) y fuera de Development falla cerrado con <see cref="HttpRequestException"/>.
/// </summary>
public sealed class ManejadorTokenDeServicio : DelegatingHandler
{
    private readonly ProveedorDeTokenDeServicio _proveedor;
    private readonly IConfiguration _configuracion;
    private readonly string _claveClientId;
    private readonly string _claveClientSecret;
    private readonly IHostEnvironment _entorno;

    public ManejadorTokenDeServicio(
        ProveedorDeTokenDeServicio proveedor,
        IConfiguration configuracion,
        string claveClientId,
        string claveClientSecret,
        IHostEnvironment entorno)
    {
        _proveedor = proveedor;
        _configuracion = configuracion;
        _claveClientId = claveClientId;
        _claveClientSecret = claveClientSecret;
        _entorno = entorno;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        string? cliente = null;
        if (request.Headers.Authorization is null)
        {
            var id = _configuracion[_claveClientId];
            var secreto = _configuracion[_claveClientSecret];
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(secreto))
            {
                cliente = id;
                request.Headers.Authorization = await _proveedor.ObtenerAsync(id, secreto, ct);
            }
            else if (!_entorno.IsDevelopment())
            {
                throw new HttpRequestException(
                    $"Faltan las credenciales M2M '{_claveClientId}' y '{_claveClientSecret}' para llamar al servicio interno.");
            }
        }

        var respuesta = await base.SendAsync(request, ct);
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            _proveedor.Invalidar(cliente, request.Headers.Authorization?.Parameter);
        return respuesta;
    }
}
