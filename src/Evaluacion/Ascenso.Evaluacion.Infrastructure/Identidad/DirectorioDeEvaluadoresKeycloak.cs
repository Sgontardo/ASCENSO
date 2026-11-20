using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Identidad;

/// <summary>Configuración del acceso a Keycloak, leída de las variables KEYCLOAK_* (.env.example).</summary>
public sealed record OpcionesKeycloak(
    string Url,
    string Realm,
    string ClientId,
    string ClientSecret,
    string RolMiembroDelComite = OpcionesKeycloak.RolPorDefecto,
    string AtributoTipoDeMiembro = OpcionesKeycloak.AtributoPorDefecto)
{
    public const string RolPorDefecto = "MiembroDelComite";
    public const string AtributoPorDefecto = "tipoDeMiembro";

    public static OpcionesKeycloak? Desde(IConfiguration configuracion)
    {
        var url = configuracion["KEYCLOAK_URL"];
        if (string.IsNullOrWhiteSpace(url))
            return null;

        return new OpcionesKeycloak(
            url.TrimEnd('/'),
            configuracion["KEYCLOAK_REALM"] ?? throw Falta("KEYCLOAK_REALM"),
            configuracion["KEYCLOAK_CLIENT_ID"] ?? throw Falta("KEYCLOAK_CLIENT_ID"),
            configuracion["KEYCLOAK_CLIENT_SECRET"] ?? throw Falta("KEYCLOAK_CLIENT_SECRET"),
            configuracion["KEYCLOAK_ROL_MIEMBRO_COMITE"] ?? RolPorDefecto,
            configuracion["KEYCLOAK_ATRIBUTO_TIPO_MIEMBRO"] ?? AtributoPorDefecto);
    }

    private static InvalidOperationException Falta(string clave) =>
        new($"Falta la variable de entorno {clave} para conectarse a Keycloak (ver .env.example).");
}

/// <summary>
/// Adaptador (capa anticorrupción) del directorio de evaluadores sobre la Admin API de Keycloak (Área 7):
/// traduce los usuarios con el rol de Miembro del comité evaluador al modelo del dominio (D-A2-08).
/// Si el usuario no tiene el atributo de tipo, se considera Interno.
/// </summary>
internal sealed class DirectorioDeEvaluadoresKeycloak : IDirectorioDeEvaluadores
{
    private const int MaximoDeUsuariosDelRol = 1000;

    private readonly HttpClient _http;
    private readonly OpcionesKeycloak _opciones;
    private string? _token;
    private DateTimeOffset _tokenVence;

    public DirectorioDeEvaluadoresKeycloak(HttpClient http, OpcionesKeycloak opciones)
    {
        _http = http;
        _opciones = opciones;
    }

    public async Task<IReadOnlyList<MiembroCandidato>> Buscar(string texto, CancellationToken ct = default)
    {
        var usuarios = await Get<List<UsuarioKeycloak>>(
            $"admin/realms/{_opciones.Realm}/roles/{Uri.EscapeDataString(_opciones.RolMiembroDelComite)}/users" +
            $"?first=0&max={MaximoDeUsuariosDelRol}&briefRepresentation=false", ct) ?? new();

        var filtro = texto.Trim().ToLowerInvariant();
        return usuarios
            .Where(u => u.Enabled)
            .Where(u => filtro.Length == 0 || u.TextoDeBusqueda().Contains(filtro))
            .Select(ACandidato)
            .ToList();
    }

    public async Task<MiembroCandidato?> Obtener(UsuarioId usuarioId, CancellationToken ct = default)
    {
        var usuario = await Get<UsuarioKeycloak>($"admin/realms/{_opciones.Realm}/users/{usuarioId.Valor}", ct);
        if (usuario is null || !usuario.Enabled)
            return null;

        var roles = await Get<List<RolKeycloak>>(
            $"admin/realms/{_opciones.Realm}/users/{usuarioId.Valor}/role-mappings/realm/composite", ct) ?? new();

        return roles.Any(r => r.Name == _opciones.RolMiembroDelComite) ? ACandidato(usuario) : null;
    }

    private MiembroCandidato ACandidato(UsuarioKeycloak u)
    {
        var nombre = $"{u.FirstName} {u.LastName}".Trim();
        var tipo = u.Attributes?.GetValueOrDefault(_opciones.AtributoTipoDeMiembro)?.FirstOrDefault();
        return new MiembroCandidato(
            new UsuarioId(u.Id),
            string.IsNullOrWhiteSpace(nombre) ? u.Username : nombre,
            Enum.TryParse<TipoDeMiembro>(tipo, ignoreCase: true, out var t) ? t : TipoDeMiembro.Interno);
    }

    private async Task<T?> Get<T>(string ruta, CancellationToken ct) where T : class
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, $"{_opciones.Url}/{ruta}");
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await Token(ct));

        using var respuesta = await _http.SendAsync(solicitud, ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
    }

    private async Task<string> Token(CancellationToken ct)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _tokenVence)
            return _token;

        using var respuesta = await _http.PostAsync(
            $"{_opciones.Url}/realms/{_opciones.Realm}/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _opciones.ClientId,
                ["client_secret"] = _opciones.ClientSecret
            }), ct);
        respuesta.EnsureSuccessStatusCode();

        var token = await respuesta.Content.ReadFromJsonAsync<TokenKeycloak>(cancellationToken: ct)
                    ?? throw new InvalidOperationException("Keycloak no devolvió un token.");
        _token = token.AccessToken;
        _tokenVence = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, token.ExpiresIn - 30));
        return _token;
    }

    private sealed record UsuarioKeycloak(
        Guid Id, string Username, string? FirstName, string? LastName, string? Email, bool Enabled,
        Dictionary<string, List<string>>? Attributes)
    {
        public string TextoDeBusqueda() => $"{FirstName} {LastName} {Username} {Email}".ToLowerInvariant();
    }

    private sealed record RolKeycloak(string Name);

    private sealed record TokenKeycloak(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
