using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Seguridad;

/// <summary>
/// ACL hacia el OTP de operaciones sensibles de Identidad (Área 7). CONTRATO PROPUESTO, por acordar:
///   POST api/identidad/otp/emitir  {actorId, operacion, huella}         -> 200 {venceEn}
///   POST api/identidad/otp/validar {actorId, operacion, huella, codigo} -> 200 {validadoEn}
///   Error de negocio: 4xx con {codigo, intentosRestantes?} (Otp.Incorrecto, Otp.Vencido, ...)
/// Sin reintentos: emitir no es idempotente y validar consume intentos.
/// </summary>
public sealed class ServicioOtpIdentidad : IServicioOtp
{
    private sealed record EmisionDto(DateTimeOffset VenceEn);
    private sealed record ValidacionDto(DateTimeOffset? ValidadoEn);
    private sealed record ErrorDto(string? Codigo, int? IntentosRestantes);

    private readonly HttpClient _http;
    private readonly IReloj _reloj;
    private readonly ILogger<ServicioOtpIdentidad> _log;

    public ServicioOtpIdentidad(HttpClient http, IReloj reloj, ILogger<ServicioOtpIdentidad> log)
    {
        _http = http;
        _reloj = reloj;
        _log = log;
    }

    public async Task<Result<EmisionDeOtp>> EmitirAsync(
        Guid actorId, string proposito, string huella, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.PostAsJsonAsync(
                "api/identidad/otp/emitir", new { actorId, operacion = proposito, huella }, ct);
            if (!resp.IsSuccessStatusCode)
                return Result.Fallo<EmisionDeOtp>(await MapearErrorAsync(resp, ct));

            var cuerpo = await resp.Content.ReadFromJsonAsync<EmisionDto>(ct);
            return cuerpo is null
                ? Result.Fallo<EmisionDeOtp>(OtpErrors.ServicioNoDisponible())
                : Result.Exito(new EmisionDeOtp(cuerpo.VenceEn));
        }
        catch (Exception ex) when (EsFalloDeTransporte(ex, ct))
        {
            _log.LogError(ex, "Identidad no respondió al emitir el OTP.");
            return Result.Fallo<EmisionDeOtp>(OtpErrors.ServicioNoDisponible());
        }
    }

    public async Task<Result<ComprobanteOtp>> ValidarAsync(
        Guid actorId, string proposito, string huella, string codigo, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.PostAsJsonAsync(
                "api/identidad/otp/validar", new { actorId, operacion = proposito, huella, codigo }, ct);
            if (!resp.IsSuccessStatusCode)
                return Result.Fallo<ComprobanteOtp>(await MapearErrorAsync(resp, ct));

            var cuerpo = await resp.Content.ReadFromJsonAsync<ValidacionDto>(ct);
            return Result.Exito(new ComprobanteOtp(proposito, actorId, huella, cuerpo?.ValidadoEn ?? _reloj.Ahora));
        }
        catch (Exception ex) when (EsFalloDeTransporte(ex, ct))
        {
            _log.LogError(ex, "Identidad no respondió al validar el OTP.");
            return Result.Fallo<ComprobanteOtp>(OtpErrors.ServicioNoDisponible());
        }
    }

    private static bool EsFalloDeTransporte(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or JsonException or NotSupportedException
        || (ex is TaskCanceledException && !ct.IsCancellationRequested);

    private static async Task<Error> MapearErrorAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if ((int)resp.StatusCode >= 500)
            return OtpErrors.ServicioNoDisponible();

        ErrorDto? e = null;
        try { e = await resp.Content.ReadFromJsonAsync<ErrorDto>(ct); } catch (JsonException) { }

        return e?.Codigo switch
        {
            "Otp.Incorrecto" => OtpErrors.Incorrecto(e.IntentosRestantes ?? 0),
            "Otp.Vencido" => OtpErrors.Vencido(),
            "Otp.IntentosAgotados" => OtpErrors.IntentosAgotados(),
            "Otp.YaUsado" => OtpErrors.YaUsado(),
            _ => OtpErrors.NoSolicitado()
        };
    }
}
