using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>HU-30. Identidad recibe la huella de la operación, sin los datos bancarios.</summary>
public sealed class ServicioOtpIdentidad(HttpClient http, IConfiguration configuracion) : IServicioOtp
{
    private sealed record Respuesta(DateTimeOffset? VenceEn, DateTimeOffset? ValidadoEn, string? Codigo);

    public Task<Result<EmisionDeOtp>> EmitirAsync(Guid actorId, string proposito, string huella, CancellationToken ct = default) =>
        EnviarAsync("emitir", new { actorId, operacion = proposito, huella },
            r => r.VenceEn is { } vence && vence != default ? new EmisionDeOtp(vence) : null, ct);

    public Task<Result<ComprobanteOtp>> ValidarAsync(Guid actorId, string proposito, string huella, string codigo,
        CancellationToken ct = default) =>
        EnviarAsync("validar", new { actorId, operacion = proposito, huella, codigo },
            r => r.ValidadoEn is { } fecha && fecha != default ? ComprobanteOtp.Crear(proposito, huella, fecha) : null, ct);

    private async Task<Result<T>> EnviarAsync<T>(string accion, object datos, Func<Respuesta, T?> convertir,
        CancellationToken ct) where T : class
    {
        try
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"api/identidad/otp/{accion}")
                { Content = JsonContent.Create(datos) };
            solicitud.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(
                http, configuracion, "PROGRAMAS_ADMINISTRACION", ct);
            using var respuesta = await http.SendAsync(solicitud, ct);
            if (respuesta.StatusCode == HttpStatusCode.TooManyRequests)
                return Result.Failure<T>(OtpErrors.DemasiadasSolicitudes);
            if (respuesta.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.UnprocessableEntity))
                return Result.Failure<T>(OtpErrors.NoDisponible);

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<Respuesta>(ct);
            if (respuesta.IsSuccessStatusCode && cuerpo is { Codigo: null } && convertir(cuerpo) is { } resultado)
                return Result.Success(resultado);
            return Result.Failure<T>(cuerpo?.Codigo switch
            {
                "Otp.Incorrecto" => OtpErrors.Incorrecto,
                "Otp.Vencido" => OtpErrors.Vencido,
                "Otp.IntentosAgotados" => OtpErrors.IntentosAgotados,
                "Otp.YaUsado" => OtpErrors.YaUsado,
                "Otp.NoSolicitado" => OtpErrors.NoSolicitado,
                "Otp.SinCorreo" => OtpErrors.SinCorreo,
                _ => OtpErrors.NoDisponible
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException
            || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return Result.Failure<T>(OtpErrors.NoDisponible);
        }
    }
}
