using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Notificaciones;

/// <summary>
/// Canal adicional SMS (HU-62 FA-3): valida el teléfono al enviar para no afectar la plataforma ni el correo, arma un
/// texto plano conciso sin datos socioeconómicos y delega en el proveedor configurado.
/// </summary>
internal sealed class CanalDeSms : ICanalDeEnvio
{
    public const int LongitudMaximaDelMensaje = 320;
    public static readonly Error SinTelefono = new("Integracion.SmsSinTelefono",
        "El destinatario no tiene un teléfono válido para enviar el SMS.");

    private readonly ICanalSms _canalSms;

    public CanalDeSms(ICanalSms canalSms) => _canalSms = canalSms;

    public Canal Canal => Canal.Sms;

    public Task<Result> EnviarAsync(Notificacion notificacion, string titulo, CancellationToken ct = default)
    {
        if (notificacion.Destinatario.Telefono is not { } telefono || !notificacion.Destinatario.TieneTelefono)
            return Task.FromResult(Result.Fallo(SinTelefono));

        return _canalSms.EnviarAsync(telefono, ArmarMensaje(notificacion, titulo), ct);
    }

    private static string ArmarMensaje(Notificacion notificacion, string titulo)
    {
        var mensaje = $"ASCENSO · {titulo}: {notificacion.Contenido.QueOcurrio}";
        var accion = notificacion.Contenido.Accion.Descripcion;
        if (!string.IsNullOrWhiteSpace(accion)
            && !string.Equals(accion, AccionEsperada.TextoNinguna, StringComparison.OrdinalIgnoreCase))
            mensaje += $" {accion}";
        return mensaje.Length > LongitudMaximaDelMensaje ? mensaje[..LongitudMaximaDelMensaje] : mensaje;
    }
}

/// <summary>Webhook HTTP del proveedor SMS: <c>SMS_WEBHOOK_URL</c> y <c>SMS_API_KEY</c> opcional (Bearer).</summary>
internal sealed class CanalSmsHttp : ICanalSms
{
    public const string ClaveWebhook = "SMS_WEBHOOK_URL";
    public const string ClaveApiKey = "SMS_API_KEY";

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;

    public CanalSmsHttp(HttpClient http, IConfiguration configuracion)
    {
        _http = http;
        _configuracion = configuracion;
    }

    public async Task<Result> EnviarAsync(string telefono, string mensaje, CancellationToken ct = default)
    {
        try
        {
            var url = _configuracion[ClaveWebhook];
            if (string.IsNullOrWhiteSpace(url))
                return Result.Fallo(new Error("Integracion.SmsNoEnviado", "SMS_WEBHOOK_URL no está configurada."));

            using var solicitud = new HttpRequestMessage(HttpMethod.Post, url.Trim())
            {
                Content = JsonContent.Create(new { telefono, mensaje })
            };
            var apiKey = _configuracion[ClaveApiKey];
            if (!string.IsNullOrWhiteSpace(apiKey))
                solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());

            using var respuesta = await _http.SendAsync(solicitud, ct);
            if (!respuesta.IsSuccessStatusCode)
                return Result.Fallo(new Error("Integracion.SmsNoEnviado",
                    $"El proveedor SMS respondió {(int)respuesta.StatusCode}."));
            return Result.Exito();
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or UriFormatException)
                                   && !ct.IsCancellationRequested)
        {
            return Result.Fallo(new Error("Integracion.SmsNoEnviado", $"No se pudo enviar el SMS: {ex.Message}"));
        }
    }
}

/// <summary>Sin <c>SMS_WEBHOOK_URL</c> (desarrollo/pruebas): el SMS se registra en el log sin datos sensibles.</summary>
internal sealed class CanalSmsEnLog : ICanalSms
{
    private readonly ILogger<CanalSmsEnLog> _logger;

    public CanalSmsEnLog(ILogger<CanalSmsEnLog> logger) => _logger = logger;

    public Task<Result> EnviarAsync(string telefono, string mensaje, CancellationToken ct = default)
    {
        var sufijo = telefono.Length >= 4 ? telefono[^4..] : "****";
        _logger.LogInformation(
            "SMS simulado: destino terminado en {Sufijo} ({Longitud} caracteres).", sufijo, mensaje.Length);
        return Task.FromResult(Result.Exito());
    }
}

/// <summary>
/// Canales adicionales por programa (HU-62 FA-3): lee <c>Notificaciones:ProgramasConSms</c> (arreglo o texto) y
/// <c>NOTIFICACIONES_PROGRAMAS_CON_SMS</c> (GUIDs separados por coma o punto y coma). Cualquier token inválido
/// impide el arranque (fail-fast).
/// </summary>
internal sealed class CanalesDelProgramaDesdeConfiguracion : ICanalesDelPrograma
{
    public const string ClaveSeccion = "Notificaciones:ProgramasConSms";
    public const string ClaveVariable = "NOTIFICACIONES_PROGRAMAS_CON_SMS";

    private readonly IReadOnlySet<Guid> _programasConSms;

    public CanalesDelProgramaDesdeConfiguracion(IConfiguration configuracion)
    {
        var programas = new HashSet<Guid>();
        Agregar(programas, configuracion[ClaveSeccion], ClaveSeccion);
        Agregar(programas, configuracion[ClaveVariable], ClaveVariable);
        foreach (var hijo in configuracion.GetSection(ClaveSeccion).GetChildren())
            Agregar(programas, hijo.Value, $"{ClaveSeccion}:{hijo.Key}");
        _programasConSms = programas;
    }

    public Task<IReadOnlyList<Canal>> AdicionalesAsync(Guid? programaId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Canal>>(
            programaId is { } id && _programasConSms.Contains(id) ? new[] { Canal.Sms } : Array.Empty<Canal>());

    private static void Agregar(HashSet<Guid> programas, string? valor, string clave)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        foreach (var token in valor.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Guid.TryParse(token, out var id) || id == Guid.Empty)
                throw new InvalidOperationException($"El programa '{token}' de {clave} no es un GUID válido.");
            programas.Add(id);
        }
    }
}
