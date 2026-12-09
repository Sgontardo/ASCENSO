using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Text;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Notificaciones;

/// <summary>Arma el correo de una notificación: qué ocurrió, la acción esperada con su fecha y el enlace.</summary>
internal static class CorreoDeNotificacion
{
    public const string ClavePortal = "PORTAL_URL";

    public static (string Asunto, string Cuerpo) Armar(Notificacion notificacion, string titulo, string? urlDelPortal)
    {
        var contenido = notificacion.Contenido;
        var cuerpo = new StringBuilder()
            .AppendLine($"Hola, {notificacion.Destinatario.Nombre}:").AppendLine()
            .AppendLine(contenido.QueOcurrio).AppendLine()
            .Append("Acción esperada: ").Append(contenido.Accion.Descripcion);
        if (contenido.Accion.FechaLimite is { } limite)
            cuerpo.Append($" (antes del {limite.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)})");
        cuerpo.AppendLine().AppendLine();
        // El donante no tiene cuenta: su enlace va en el texto, no hay pantalla de la plataforma que abrir.
        if (notificacion.Destinatario.Tipo != TipoDeDestinatario.Donante)
            cuerpo.AppendLine($"Véalo en la plataforma: {(urlDelPortal ?? string.Empty).TrimEnd('/')}{contenido.Enlace}").AppendLine();
        cuerpo
            .AppendLine("Fundación ASCENSO · Este es un mensaje automático, no lo responda.");
        return ($"ASCENSO · {titulo}", cuerpo.ToString());
    }
}

/// <summary>
/// Correo por SMTP: <c>SMTP_HOST</c>, <c>SMTP_PORT</c> (587), <c>SMTP_SSL</c> (true), <c>SMTP_USUARIO</c>,
/// <c>SMTP_CONTRASENA</c>, <c>SMTP_REMITENTE</c> y <c>PORTAL_URL</c> para los enlaces.
/// </summary>
internal sealed class CanalDeCorreoSmtp : ICanalDeEnvio
{
    public const string ClaveHost = "SMTP_HOST";

    private readonly IConfiguration _configuracion;

    public CanalDeCorreoSmtp(IConfiguration configuracion) => _configuracion = configuracion;

    public Canal Canal => Canal.Correo;

    public async Task<Result> EnviarAsync(Notificacion notificacion, string titulo, CancellationToken ct = default)
    {
        var (asunto, cuerpo) = CorreoDeNotificacion.Armar(notificacion, titulo, _configuracion[CorreoDeNotificacion.ClavePortal]);
        using var mensaje = new MailMessage(_configuracion["SMTP_REMITENTE"] ?? "no-responder@ascenso.local",
            notificacion.Destinatario.Correo!, asunto, cuerpo);
        using var cliente = new SmtpClient(_configuracion[ClaveHost], _configuracion.GetValue("SMTP_PORT", 587))
        {
            EnableSsl = _configuracion.GetValue("SMTP_SSL", true)
        };
        if (_configuracion["SMTP_USUARIO"] is { Length: > 0 } usuario)
            cliente.Credentials = new NetworkCredential(usuario, _configuracion["SMTP_CONTRASENA"]);

        try
        {
            await cliente.SendMailAsync(mensaje, ct);
            return Result.Exito();
        }
        catch (SmtpException ex)
        {
            return Result.Fallo(new Error("Integracion.CorreoNoEnviado", ex.Message));
        }
    }
}

/// <summary>Sin <c>SMTP_HOST</c> (desarrollo): el correo se escribe en el log en lugar de enviarse.</summary>
internal sealed class CanalDeCorreoEnLog : ICanalDeEnvio
{
    private readonly IConfiguration _configuracion;
    private readonly ILogger<CanalDeCorreoEnLog> _logger;

    public CanalDeCorreoEnLog(IConfiguration configuracion, ILogger<CanalDeCorreoEnLog> logger)
    {
        _configuracion = configuracion;
        _logger = logger;
    }

    public Canal Canal => Canal.Correo;

    public Task<Result> EnviarAsync(Notificacion notificacion, string titulo, CancellationToken ct = default)
    {
        var (asunto, _) = CorreoDeNotificacion.Armar(notificacion, titulo, _configuracion[CorreoDeNotificacion.ClavePortal]);
        _logger.LogInformation("Correo simulado de la notificación {NotificacionId}: {Asunto}", notificacion.Id, asunto);
        return Task.FromResult(Result.Exito());
    }
}
