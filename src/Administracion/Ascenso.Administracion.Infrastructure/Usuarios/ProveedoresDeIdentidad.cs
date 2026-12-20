using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Domain.Usuarios;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Administracion.Infrastructure.Usuarios;

/// <summary>
/// Keycloak por su API de administración, con la cuenta de servicio <c>KEYCLOAK_ADMIN_CLIENTE_ID</c> /
/// <c>KEYCLOAK_ADMIN_CLIENTE_SECRETO</c> (client credentials; necesita los roles <c>manage-users</c> y
/// <c>view-users</c> de <c>realm-management</c>).
/// </summary>
internal sealed class ProveedorDeIdentidadKeycloak : IProveedorDeIdentidad
{
    private static readonly string[] AccionesDeInvitacion = { "UPDATE_PASSWORD", "CONFIGURE_TOTP" };

    private readonly HttpClient _http;
    private readonly ILogger<ProveedorDeIdentidadKeycloak> _logger;
    private readonly string _base;
    private readonly string _realm;
    private readonly string _clienteId;
    private readonly string _secreto;
    private readonly SemaphoreSlim _candado = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenVenceEn;

    public ProveedorDeIdentidadKeycloak(HttpClient http, IConfiguration configuracion, ILogger<ProveedorDeIdentidadKeycloak> logger)
    {
        _http = http;
        _logger = logger;
        _base = (configuracion["KEYCLOAK_URL"] ?? string.Empty).TrimEnd('/');
        _realm = configuracion["KEYCLOAK_REALM"] ?? string.Empty;
        _clienteId = configuracion["KEYCLOAK_ADMIN_CLIENTE_ID"] ?? string.Empty;
        _secreto = configuracion["KEYCLOAK_ADMIN_CLIENTE_SECRETO"] ?? string.Empty;
        _clienteDelPortal = configuracion["Cuentas:ClienteDelPortal"];
        _urlDelPortal = configuracion["Cuentas:UrlDelPortal"];
    }

    private readonly string? _clienteDelPortal;
    private readonly string? _urlDelPortal;

    private string Admin => $"{_base}/admin/realms/{_realm}";

    public Task<Result<CuentaExistente?>> BuscarPorCorreoAsync(Correo correo, CancellationToken ct = default) =>
        Intentar<CuentaExistente?>("buscar la cuenta", async () =>
        {
            var cuentas = await Leer<List<UsuarioKc>>(HttpMethod.Get, $"/users?email={Uri.EscapeDataString(correo.Valor)}&exact=true", ct) ?? new();
            if (cuentas.FirstOrDefault(c => string.Equals(c.Email, correo.Valor, StringComparison.OrdinalIgnoreCase)) is not { } cuenta)
                return null;
            var roles = await Leer<List<RolKc>>(HttpMethod.Get, $"/users/{cuenta.Id}/role-mappings/realm", ct) ?? new();
            return new CuentaExistente(new UsuarioId(Guid.Parse(cuenta.Id)), roles.Select(r => r.Name).ToList());
        }, ct);

    public Task<Result<UsuarioId>> CrearCuentaEInvitarAsync(Correo correo, string nombre, string rol, CancellationToken ct = default) =>
        Intentar("crear la cuenta", async () =>
        {
            using var respuesta = await Enviar(HttpMethod.Post, "/users", new
            {
                username = correo.Valor, email = correo.Valor, firstName = nombre, enabled = true, emailVerified = true,
                requiredActions = AccionesDeInvitacion
            }, ct);
            respuesta.EnsureSuccessStatusCode();
            var id = new UsuarioId(Guid.Parse(respuesta.Headers.Location!.Segments[^1]));

            await AgregarRol(id, rol, ct);
            (await Enviar(HttpMethod.Put, $"/users/{id}/execute-actions-email", AccionesDeInvitacion, ct)).EnsureSuccessStatusCode();
            return id;
        }, ct);

    public Task<Result> CambiarRolAsync(UsuarioId id, string rolAnterior, string rolNuevo, CancellationToken ct = default) =>
        Intentar("cambiar el rol", async () =>
        {
            await AgregarRol(id, rolNuevo, ct);
            var anterior = await Leer<RolKc>(HttpMethod.Get, $"/roles/{Uri.EscapeDataString(rolAnterior)}", ct);
            (await Enviar(HttpMethod.Delete, $"/users/{id}/role-mappings/realm", new[] { anterior }, ct)).EnsureSuccessStatusCode();
        }, ct);

    public Task<Result> DeshabilitarAsync(UsuarioId id, CancellationToken ct = default) =>
        Intentar("deshabilitar la cuenta", async () =>
        {
            (await Enviar(HttpMethod.Put, $"/users/{id}", new { enabled = false }, ct)).EnsureSuccessStatusCode();
            (await Enviar(HttpMethod.Post, $"/users/{id}/logout", null, ct)).EnsureSuccessStatusCode();
        }, ct);

    public Task<Result> HabilitarAsync(UsuarioId id, CancellationToken ct = default) =>
        Intentar("habilitar la cuenta", async () =>
        {
            (await Enviar(HttpMethod.Put, $"/users/{id}", new { enabled = true }, ct)).EnsureSuccessStatusCode();
        }, ct);

    public Task<Result> RestablecerSegundoFactorAsync(UsuarioId id, CancellationToken ct = default) =>
        Intentar("restablecer el segundo factor", async () =>
        {
            var credenciales = await Leer<List<CredencialKc>>(HttpMethod.Get, $"/users/{id}/credentials", ct) ?? new();
            foreach (var otp in credenciales.Where(c => c.Type == "otp"))
                (await Enviar(HttpMethod.Delete, $"/users/{id}/credentials/{otp.Id}", null, ct)).EnsureSuccessStatusCode();
            (await Enviar(HttpMethod.Put, $"/users/{id}", new { requiredActions = new[] { "CONFIGURE_TOTP" } }, ct)).EnsureSuccessStatusCode();
            (await Enviar(HttpMethod.Post, $"/users/{id}/logout", null, ct)).EnsureSuccessStatusCode();
        }, ct);

    public Task<Result<UsuarioId>> CrearCuentaDePostulanteAsync(Correo correo, string nombre, string contrasena, CancellationToken ct = default) =>
        IntentarConResultado("crear la cuenta del postulante", async () =>
        {
            using var respuesta = await Enviar(HttpMethod.Post, "/users", new
            {
                username = correo.Valor, email = correo.Valor, firstName = nombre, enabled = true, emailVerified = false,
                requiredActions = new[] { "VERIFY_EMAIL" },
                credentials = new[] { new { type = "password", value = contrasena, temporary = false } }
            }, ct);
            if (respuesta.StatusCode == HttpStatusCode.Conflict) return Result.Fallo<UsuarioId>(CuentasErrors.CorreoNoDisponible);
            if (respuesta.StatusCode == HttpStatusCode.BadRequest &&
                (await respuesta.Content.ReadAsStringAsync(ct)).Contains("invalidPassword", StringComparison.OrdinalIgnoreCase))
                return Result.Fallo<UsuarioId>(CuentasErrors.ContrasenaDebil);
            respuesta.EnsureSuccessStatusCode();
            var id = new UsuarioId(Guid.Parse(respuesta.Headers.Location!.Segments[^1]));
            await AgregarRol(id, Cuenta.RolPostulante, ct);
            return Result.Exito(id);
        }, ct);

    public Task<Result> EnviarVerificacionAsync(UsuarioId id, CancellationToken ct = default) => EnviarAcciones(id, "VERIFY_EMAIL", ct);

    public Task<Result> EnviarRecuperacionAsync(UsuarioId id, CancellationToken ct = default) => EnviarAcciones(id, "UPDATE_PASSWORD", ct);

    public Task<Result> AgregarRolAsync(UsuarioId id, string rol, CancellationToken ct = default) =>
        Intentar("agregar el rol", () => AgregarRol(id, rol, ct), ct);

    public Task<Result> EstablecerAtributoAsync(UsuarioId id, string nombre, string valor, CancellationToken ct = default) =>
        Intentar("establecer el atributo del usuario", async () =>
        {
            using var get = await Enviar(HttpMethod.Get, $"/users/{id}", null, ct);
            get.EnsureSuccessStatusCode();
            var usuario = JsonNode.Parse(await get.Content.ReadAsStringAsync(ct))?.AsObject()
                          ?? throw new HttpRequestException("Keycloak no devolvió la representación del usuario.");
            if (usuario["attributes"] is not JsonObject atributos)
            {
                atributos = new JsonObject();
                usuario["attributes"] = atributos;
            }
            atributos[nombre] = new JsonArray(valor);
            using var put = await Enviar(HttpMethod.Put, $"/users/{id}", usuario, ct);
            put.EnsureSuccessStatusCode();
        }, ct);

    /// <summary>
    /// Correo de Keycloak con el enlace de la acción: la vigencia la fija el realm
    /// (<c>actionTokenGeneratedByAdminLifespan</c>, 24 horas por defecto). Con <c>Cuentas:ClienteDelPortal</c> y
    /// <c>Cuentas:UrlDelPortal</c>, al terminar la persona vuelve al portal.
    /// </summary>
    private async Task<Result> EnviarAcciones(UsuarioId id, string accion, CancellationToken ct)
    {
        try
        {
            var ruta = $"/users/{id}/execute-actions-email";
            var parametros = new List<string>();
            if (!string.IsNullOrWhiteSpace(_clienteDelPortal) && !string.IsNullOrWhiteSpace(_urlDelPortal))
            {
                parametros.Add($"client_id={Uri.EscapeDataString(_clienteDelPortal)}");
                parametros.Add($"redirect_uri={Uri.EscapeDataString(_urlDelPortal)}");
            }
            if (parametros.Count > 0) ruta += "?" + string.Join("&", parametros);
            using var respuesta = await Enviar(HttpMethod.Put, ruta, new[] { accion }, ct);
            if (respuesta.IsSuccessStatusCode) return Result.Exito();
            _logger.LogError("Keycloak no envió el correo {Accion} ({Estado}): {Detalle}", accion, (int)respuesta.StatusCode,
                await respuesta.Content.ReadAsStringAsync(ct));
            return Result.Fallo(ErroresDeIdentidad.CorreoNoEnviado);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Keycloak: no se pudo enviar el correo {Accion}.", accion);
            return Result.Fallo(ErroresDeIdentidad.ProveedorNoDisponible);
        }
    }

    private async Task AgregarRol(UsuarioId id, string rol, CancellationToken ct)
    {
        var representacion = await Leer<RolKc>(HttpMethod.Get, $"/roles/{Uri.EscapeDataString(rol)}", ct)
                             ?? throw new HttpRequestException($"El rol {rol} no existe en el realm.");
        (await Enviar(HttpMethod.Post, $"/users/{id}/role-mappings/realm", new[] { representacion }, ct)).EnsureSuccessStatusCode();
    }

    private async Task<T?> Leer<T>(HttpMethod metodo, string ruta, CancellationToken ct)
    {
        using var respuesta = await Enviar(metodo, ruta, null, ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound) return default;
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(ct);
    }

    private async Task<HttpResponseMessage> Enviar(HttpMethod metodo, string ruta, object? cuerpo, CancellationToken ct)
    {
        var solicitud = new HttpRequestMessage(metodo, Admin + ruta);
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await Token(ct));
        if (cuerpo is not null) solicitud.Content = JsonContent.Create(cuerpo);
        return await _http.SendAsync(solicitud, ct);
    }

    private async Task<string> Token(CancellationToken ct)
    {
        await _candado.WaitAsync(ct);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenVenceEn) return _token;
            using var respuesta = await _http.PostAsync($"{_base}/realms/{_realm}/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials", ["client_id"] = _clienteId, ["client_secret"] = _secreto
                }), ct);
            respuesta.EnsureSuccessStatusCode();
            var token = await respuesta.Content.ReadFromJsonAsync<TokenKc>(ct) ?? throw new HttpRequestException("Keycloak no devolvió un token.");
            _token = token.AccessToken;
            _tokenVenceEn = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, token.ExpiresIn - 30));
            return _token;
        }
        finally
        {
            _candado.Release();
        }
    }

    private async Task<Result<T>> Intentar<T>(string que, Func<Task<T>> accion, CancellationToken ct)
    {
        try
        {
            return Result.Exito(await accion());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FormatException && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Keycloak: no se pudo {Que}.", que);
            return Result.Fallo<T>(ErroresDeIdentidad.ProveedorNoDisponible);
        }
    }

    private async Task<Result<T>> IntentarConResultado<T>(string que, Func<Task<Result<T>>> accion, CancellationToken ct)
    {
        var resultado = await Intentar(que, accion, ct);
        return resultado.EsExito ? resultado.Valor : Result.Fallo<T>(resultado.Error);
    }

    private async Task<Result> Intentar(string que, Func<Task> accion, CancellationToken ct)
    {
        var resultado = await Intentar(que, async () => { await accion(); return true; }, ct);
        return resultado.EsExito ? Result.Exito() : Result.Fallo(resultado.Error);
    }

    private sealed record UsuarioKc(string Id, string? Email);
    private sealed record RolKc(string? Id, string Name);
    private sealed record CredencialKc(string Id, string Type);
    private sealed record TokenKc(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}

/// <summary>
/// Solo Development y pruebas: cuentas en memoria. Las cuentas previas (p. ej. un becario) se declaran en
/// <c>ProveedorDeIdentidadSimulado:Cuentas</c> con <c>Correo</c> y <c>Rol</c>.
/// </summary>
public sealed class ProveedorDeIdentidadSimulado : IProveedorDeIdentidad
{
    public const string ClaveUsar = "ProveedorDeIdentidad:UsarSimulado";
    public const string SeccionCuentas = "ProveedorDeIdentidadSimulado:Cuentas";

    private readonly ConcurrentDictionary<string, CuentaSimulada> _porCorreo = new(StringComparer.OrdinalIgnoreCase);

    public ProveedorDeIdentidadSimulado(IConfiguration configuracion)
    {
        foreach (var cuenta in configuracion.GetSection(SeccionCuentas).GetChildren())
            if (cuenta["Correo"] is { Length: > 0 } correo)
                _porCorreo[correo] = new CuentaSimulada(UsuarioId.Nuevo(), correo, new HashSet<string> { cuenta["Rol"] ?? "Postulante" });
    }

    /// <summary>Para las pruebas: hace fallar la siguiente operación como un Keycloak caído.</summary>
    public bool Fallar { get; set; }

    public CuentaSimulada? Cuenta(UsuarioId id) => _porCorreo.Values.FirstOrDefault(c => c.Id == id);

    public Task<Result<CuentaExistente?>> BuscarPorCorreoAsync(Correo correo, CancellationToken ct = default) =>
        Responder<CuentaExistente?>(() => _porCorreo.TryGetValue(correo.Valor, out var c) ? new CuentaExistente(c.Id, c.Roles.ToList()) : null);

    public Task<Result<UsuarioId>> CrearCuentaEInvitarAsync(Correo correo, string nombre, string rol, CancellationToken ct = default) =>
        Responder(() =>
        {
            var cuenta = new CuentaSimulada(UsuarioId.Nuevo(), correo.Valor, new HashSet<string> { rol }) { Invitada = true };
            _porCorreo[correo.Valor] = cuenta;
            return cuenta.Id;
        });

    public Task<Result> CambiarRolAsync(UsuarioId id, string rolAnterior, string rolNuevo, CancellationToken ct = default) =>
        Hacer(id, c => { c.Roles.Remove(rolAnterior); c.Roles.Add(rolNuevo); });

    public Task<Result> DeshabilitarAsync(UsuarioId id, CancellationToken ct = default) =>
        Hacer(id, c => { c.Habilitada = false; c.SesionesCerradas++; });

    public Task<Result> HabilitarAsync(UsuarioId id, CancellationToken ct = default) => Hacer(id, c => c.Habilitada = true);

    public Task<Result> RestablecerSegundoFactorAsync(UsuarioId id, CancellationToken ct = default) =>
        Hacer(id, c => c.SegundoFactorPendiente = true);

    /// <summary>Para las pruebas: hace fallar el envío de los correos de Keycloak (SMTP caído).</summary>
    public bool FallarCorreos { get; set; }

    public Task<Result<UsuarioId>> CrearCuentaDePostulanteAsync(Correo correo, string nombre, string contrasena, CancellationToken ct = default) =>
        Responder(() =>
        {
            var cuenta = new CuentaSimulada(UsuarioId.Nuevo(), correo.Valor, new HashSet<string> { Domain.Cuentas.Cuenta.RolPostulante });
            _porCorreo[correo.Valor] = cuenta;
            return cuenta.Id;
        });

    public Task<Result> EnviarVerificacionAsync(UsuarioId id, CancellationToken ct = default) =>
        FallarCorreos ? Task.FromResult(Result.Fallo(ErroresDeIdentidad.CorreoNoEnviado)) : Hacer(id, c => c.Verificaciones++);

    public Task<Result> EnviarRecuperacionAsync(UsuarioId id, CancellationToken ct = default) =>
        FallarCorreos ? Task.FromResult(Result.Fallo(ErroresDeIdentidad.CorreoNoEnviado)) : Hacer(id, c => c.Recuperaciones++);

    public Task<Result> AgregarRolAsync(UsuarioId id, string rol, CancellationToken ct = default) => Hacer(id, c => c.Roles.Add(rol));

    public Task<Result> EstablecerAtributoAsync(UsuarioId id, string nombre, string valor, CancellationToken ct = default) =>
        Hacer(id, c => c.Atributos[nombre] = valor);

    private Task<Result<T>> Responder<T>(Func<T> accion)
    {
        if (Fallar) return Task.FromResult(Result.Fallo<T>(ErroresDeIdentidad.ProveedorNoDisponible));
        lock (_porCorreo) return Task.FromResult(Result.Exito(accion()));
    }

    private Task<Result> Hacer(UsuarioId id, Action<CuentaSimulada> accion)
    {
        if (Fallar) return Task.FromResult(Result.Fallo(ErroresDeIdentidad.ProveedorNoDisponible));
        lock (_porCorreo)
        {
            if (Cuenta(id) is { } cuenta) accion(cuenta);
        }
        return Task.FromResult(Result.Exito());
    }
}

public sealed class CuentaSimulada(UsuarioId id, string correo, HashSet<string> roles)
{
    public UsuarioId Id { get; } = id;
    public string Correo { get; } = correo;
    public HashSet<string> Roles { get; } = roles;
    public bool Habilitada { get; set; } = true;
    public bool Invitada { get; set; }
    public int SesionesCerradas { get; set; }
    public bool SegundoFactorPendiente { get; set; }
    public int Verificaciones { get; set; }
    public int Recuperaciones { get; set; }
    public Dictionary<string, string> Atributos { get; } = new(StringComparer.Ordinal);
}

/// <summary>Sin cuenta de servicio de Keycloak configurada no se pueden gestionar cuentas: todo responde 503.</summary>
internal sealed class ProveedorDeIdentidadNoDisponible : IProveedorDeIdentidad
{
    private static Task<Result<T>> No<T>() => Task.FromResult(Result.Fallo<T>(ErroresDeIdentidad.ProveedorNoDisponible));
    private static Task<Result> No() => Task.FromResult(Result.Fallo(ErroresDeIdentidad.ProveedorNoDisponible));

    public Task<Result<CuentaExistente?>> BuscarPorCorreoAsync(Correo correo, CancellationToken ct = default) => No<CuentaExistente?>();
    public Task<Result<UsuarioId>> CrearCuentaEInvitarAsync(Correo correo, string nombre, string rol, CancellationToken ct = default) => No<UsuarioId>();
    public Task<Result> CambiarRolAsync(UsuarioId id, string rolAnterior, string rolNuevo, CancellationToken ct = default) => No();
    public Task<Result> DeshabilitarAsync(UsuarioId id, CancellationToken ct = default) => No();
    public Task<Result> HabilitarAsync(UsuarioId id, CancellationToken ct = default) => No();
    public Task<Result> RestablecerSegundoFactorAsync(UsuarioId id, CancellationToken ct = default) => No();
    public Task<Result<UsuarioId>> CrearCuentaDePostulanteAsync(Correo correo, string nombre, string contrasena, CancellationToken ct = default) => No<UsuarioId>();
    public Task<Result> EnviarVerificacionAsync(UsuarioId id, CancellationToken ct = default) => No();
    public Task<Result> EnviarRecuperacionAsync(UsuarioId id, CancellationToken ct = default) => No();
    public Task<Result> AgregarRolAsync(UsuarioId id, string rol, CancellationToken ct = default) => No();
    public Task<Result> EstablecerAtributoAsync(UsuarioId id, string nombre, string valor, CancellationToken ct = default) => No();
}
