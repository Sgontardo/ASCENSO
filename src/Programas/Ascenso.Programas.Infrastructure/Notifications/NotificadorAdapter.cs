using System.Collections.Concurrent;
using Ascenso.Programas.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Notifications;

/// <summary>
/// Adaptador de notificaciones al Coordinador con reintento en segundo plano (3.2.2, CA-26.5).
/// Ejecuta fuera de la transacción de negocio.
/// </summary>
public sealed class NotificadorAdapter : INotificador
{
    private readonly ILogger<NotificadorAdapter>? _logger;
    private readonly ConcurrentBag<NotificacionEnviada> _historial = new();

    public NotificadorAdapter(ILogger<NotificadorAdapter>? logger = null)
    {
        _logger = logger;
    }

    public IReadOnlyCollection<NotificacionEnviada> NotificacionesEnviadas => _historial.ToList();

    public Task NotificarCoordinadorAsync(
        Guid coordinadorId,
        string nombrePrograma,
        string accionRequerida,
        CancellationToken ct = default)
        => EnviarConReintentoAsync(coordinadorId, "Coordinador", nombrePrograma, accionRequerida, ct);

    /// <summary>HU-27 (tarea 4.4): aviso a la Dirección de un programa pendiente de aprobación.</summary>
    public Task NotificarDireccionAsync(
        Guid programaId,
        string nombrePrograma,
        string accionRequerida,
        CancellationToken ct = default)
        => EnviarConReintentoAsync(programaId, "Direccion", nombrePrograma, accionRequerida, ct);

    private Task EnviarConReintentoAsync(
        Guid destinoId,
        string destinatario,
        string nombrePrograma,
        string accionRequerida,
        CancellationToken ct)
    {
        // Se ejecuta en segundo plano con política de reintentos, fuera de la transacción de negocio
        _ = Task.Run(async () =>
        {
            const int maxReintentos = 3;
            var intento = 0;
            var enviado = false;

            while (intento < maxReintentos && !enviado)
            {
                intento++;
                try
                {
                    _historial.Add(new NotificacionEnviada(destinoId, nombrePrograma, accionRequerida, DateTimeOffset.UtcNow, destinatario));
                    _logger?.LogInformation(
                        "Notificación enviada a {Destinatario} ({DestinoId}) para el programa '{Programa}' (Intento {Intento}).",
                        destinatario, destinoId, nombrePrograma, intento);
                    enviado = true;
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(
                        ex,
                        "Fallo al enviar notificación a {Destinatario} ({DestinoId}). Reintento {Intento}/{Max}.",
                        destinatario, destinoId, intento, maxReintentos);

                    if (intento < maxReintentos)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(100 * intento), ct);
                    }
                }
            }
        }, ct);

        return Task.CompletedTask;
    }
}

public sealed record NotificacionEnviada(
    Guid CoordinadorId,
    string NombrePrograma,
    string AccionRequerida,
    DateTimeOffset FechaEnvio,
    string Destinatario = "Coordinador");
