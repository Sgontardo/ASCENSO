using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json.Serialization;
using Ascenso.Administracion.Application.Verificacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Verificacion;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Administracion.Infrastructure.Verificacion;

internal sealed class CodigosDeVerificacionRepository : ICodigosDeVerificacionRepository
{
    private readonly AdministracionDbContext _db;

    public CodigosDeVerificacionRepository(AdministracionDbContext db) => _db = db;

    public Task<CodigoDeVerificacion?> UltimoAsync(UsuarioId actor, string operacion, string huella, CancellationToken ct = default) =>
        _db.CodigosDeVerificacion
            .Where(c => c.ActorId == actor && c.Operacion == operacion && c.Huella == huella)
            .OrderByDescending(c => c.EmitidoEn)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<CodigoDeVerificacion>> VigentesAsync(
        UsuarioId actor, string operacion, string huella, CancellationToken ct = default) =>
        await _db.CodigosDeVerificacion
            .Where(c => c.ActorId == actor && c.Operacion == operacion && c.Huella == huella && c.Estado == EstadoDeCodigo.Vigente)
            .ToListAsync(ct);

    public Task<int> EmitidosDesdeAsync(UsuarioId actor, DateTimeOffset desde, CancellationToken ct = default) =>
        _db.CodigosDeVerificacion.CountAsync(c => c.ActorId == actor && c.EmitidoEn >= desde, ct);

    public void Agregar(CodigoDeVerificacion codigo) => _db.CodigosDeVerificacion.Add(codigo);
}

/// <summary>
/// Correo de la cuenta leído de Keycloak (API de administración, <c>GET /admin/realms/{realm}/users/{id}</c>) con
/// un cliente confidencial con cuenta de servicio y el rol <c>view-users</c> de <c>realm-management</c>:
/// <c>KEYCLOAK_ADMIN_CLIENTE_ID</c> y <c>KEYCLOAK_ADMIN_CLIENTE_SECRETO</c>.
/// </summary>
internal sealed class DirectorioDeCuentasKeycloak : IDirectorioDeCuentas
{
    public const string ClaveClienteId = "KEYCLOAK_ADMIN_CLIENTE_ID";
    public const string ClaveClienteSecreto = "KEYCLOAK_ADMIN_CLIENTE_SECRETO";

    private static readonly Error NoDisponible = new("Integracion.DirectorioDeCuentasNoDisponible",
        "No se pudo consultar la cuenta en el servicio de identidad. Intente de nuevo más tarde.");

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<DirectorioDeCuentasKeycloak> _logger;
    private readonly SemaphoreSlim _cerrojo = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenVenceEn;

    public DirectorioDeCuentasKeycloak(HttpClient http, IConfiguration configuracion, ILogger<DirectorioDeCuentasKeycloak> logger)
    {
        _http = http;
        _configuracion = configuracion;
        _logger = logger;
    }

    private string Realm => _configuracion["KEYCLOAK_REALM"] ?? "ascenso";
    private string Base => (_configuracion["KEYCLOAK_URL"] ?? string.Empty).TrimEnd('/');

    public async Task<Result<string?>> CorreoDeAsync(UsuarioId cuenta, CancellationToken ct = default)
    {
        try
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, $"{Base}/admin/realms/{Realm}/users/{cuenta.Valor}");
            solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
            using var respuesta = await _http.SendAsync(solicitud, ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return Result.Exito<string?>(null);
            respuesta.EnsureSuccessStatusCode();
            var usuario = await respuesta.Content.ReadFromJsonAsync<UsuarioDeKeycloak>(ct);
            return Result.Exito(usuario is { Enabled: true } ? usuario.Email : null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                       && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo leer la cuenta {CuentaId} en Keycloak.", cuenta);
            return Result.Fallo<string?>(NoDisponible);
        }
    }

    private async Task<string> TokenAsync(CancellationToken ct)
    {
        await _cerrojo.WaitAsync(ct);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenVenceEn)
                return _token;

            using var respuesta = await _http.PostAsync($"{Base}/realms/{Realm}/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = _configuracion[ClaveClienteId]!,
                    ["client_secret"] = _configuracion[ClaveClienteSecreto] ?? string.Empty
                }), ct);
            respuesta.EnsureSuccessStatusCode();
            var token = await respuesta.Content.ReadFromJsonAsync<TokenDeKeycloak>(ct)
                        ?? throw new HttpRequestException("Keycloak no devolvió un token.");
            _token = token.AccessToken;
            _tokenVenceEn = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, token.ExpiresIn - 30));
            return _token;
        }
        finally
        {
            _cerrojo.Release();
        }
    }

    private sealed record UsuarioDeKeycloak(string? Email, bool Enabled);

    private sealed record TokenDeKeycloak(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}

/// <summary>
/// Solo Development: correos de <c>DirectorioDeCuentasSimulado:{cuentaId}</c>; una cuenta que no está en la lista
/// recibe <c>{cuentaId}@ascenso.local</c>, para poder probar con cualquier usuario.
/// </summary>
internal sealed class DirectorioDeCuentasSimulado : IDirectorioDeCuentas
{
    public const string ClaveUsar = "DirectorioDeCuentas:UsarSimulado";
    public const string Seccion = "DirectorioDeCuentasSimulado";

    private readonly IConfigurationSection _seccion;

    public DirectorioDeCuentasSimulado(IConfiguration configuracion) => _seccion = configuracion.GetSection(Seccion);

    public Task<Result<string?>> CorreoDeAsync(UsuarioId cuenta, CancellationToken ct = default) =>
        Task.FromResult(Result.Exito<string?>(_seccion[cuenta.Valor.ToString()] ?? $"{cuenta.Valor}@ascenso.local"));
}

/// <summary>Sin Keycloak de administración configurado no se sabe a qué correo enviar el código.</summary>
internal sealed class DirectorioDeCuentasNoDisponible : IDirectorioDeCuentas
{
    private static readonly Error NoConfigurado = new("Integracion.DirectorioDeCuentasNoConfigurado",
        "El servicio de identidad no tiene configurado el acceso a las cuentas para enviar códigos de verificación.");

    public Task<Result<string?>> CorreoDeAsync(UsuarioId cuenta, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<string?>(NoConfigurado));
}

/// <summary>
/// Envío del código por SMTP: <c>SMTP_HOST</c>, <c>SMTP_PORT</c> (587), <c>SMTP_SSL</c> (true), <c>SMTP_USUARIO</c>,
/// <c>SMTP_CONTRASENA</c> y <c>SMTP_REMITENTE</c>. Nunca se escribe el código en el log.
/// </summary>
internal sealed class EnvioDeCodigoPorCorreo : IEnvioDeCodigo
{
    public const string ClaveHost = "SMTP_HOST";

    private readonly IConfiguration _configuracion;
    private readonly ILogger<EnvioDeCodigoPorCorreo> _logger;

    public EnvioDeCodigoPorCorreo(IConfiguration configuracion, ILogger<EnvioDeCodigoPorCorreo> logger)
    {
        _configuracion = configuracion;
        _logger = logger;
    }

    public async Task<Result> EnviarAsync(string correo, string codigo, string operacion, DateTimeOffset venceEn, CancellationToken ct = default)
    {
        try
        {
            using var mensaje = new MailMessage(_configuracion["SMTP_REMITENTE"] ?? "no-responder@ascenso.local", correo)
            {
                Subject = "ASCENSO: su código de verificación",
                Body = $"Su código de verificación es {codigo}.\n\n" +
                       $"Vence a las {venceEn:HH:mm} (UTC) y sirve una sola vez para confirmar la operación que está realizando.\n" +
                       "Si usted no pidió este código, no lo comparta con nadie e informe a la Fundación."
            };
            using var cliente = new SmtpClient(_configuracion[ClaveHost], _configuracion.GetValue("SMTP_PORT", 587))
            {
                EnableSsl = _configuracion.GetValue("SMTP_SSL", true)
            };
            if (_configuracion["SMTP_USUARIO"] is { Length: > 0 } usuario)
                cliente.Credentials = new NetworkCredential(usuario, _configuracion["SMTP_CONTRASENA"]);
            await cliente.SendMailAsync(mensaje, ct);
            return Result.Exito();
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo enviar el código de verificación de la operación {Operacion}.", operacion);
            return VerificacionErrors.EnvioNoDisponible;
        }
    }
}

/// <summary>Sin SMTP fuera de desarrollo no hay cómo hacer llegar el código.</summary>
internal sealed class EnvioDeCodigoNoDisponible : IEnvioDeCodigo
{
    public Task<Result> EnviarAsync(string correo, string codigo, string operacion, DateTimeOffset venceEn, CancellationToken ct = default) =>
        Task.FromResult<Result>(VerificacionErrors.EnvioNoDisponible);
}

/// <summary>
/// SOLO Development sin SMTP: escribe el código en el log para poder probar a mano (igual que el OTP simulado de
/// Desembolsos). La API lo registra únicamente en el entorno Development.
/// </summary>
public sealed class EnvioDeCodigoEnLog : IEnvioDeCodigo
{
    private readonly ILogger<EnvioDeCodigoEnLog> _logger;

    public EnvioDeCodigoEnLog(ILogger<EnvioDeCodigoEnLog> logger) => _logger = logger;

    public Task<Result> EnviarAsync(string correo, string codigo, string operacion, DateTimeOffset venceEn, CancellationToken ct = default)
    {
        _logger.LogWarning("CÓDIGO DE VERIFICACIÓN (solo desarrollo) para la operación {Operacion}: {Codigo}", operacion, codigo);
        return Task.FromResult(Result.Exito());
    }
}
