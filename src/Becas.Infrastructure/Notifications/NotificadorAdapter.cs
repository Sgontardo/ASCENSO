using System.Collections.Concurrent;
using Becas.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Becas.Infrastructure.Notifications;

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

    public async Task NotificarCoordinadorAsync(
        Guid coordinadorId,
        string nombrePrograma,
        string accionRequerida,
        CancellationToken ct = default)
    {
        // Se ejecuta en segundo plano con política de reintentos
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
                    _historial.Add(new NotificacionEnviada(coordinadorId, nombrePrograma, accionRequerida, DateTimeOffset.UtcNow));
                    _logger?.LogInformation(
                        "Notificación enviada al Coordinador {CoordinadorId} para el programa '{Programa}' (Intento {Intento}).",
                        coordinadorId, nombrePrograma, intento);
                    enviado = true;
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(
                        ex,
                        "Fallo al enviar notificación al Coordinador {CoordinadorId}. Reintento {Intento}/{Max}.",
                        coordinadorId, intento, maxReintentos);

                    if (intento < maxReintentos)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(100 * intento), ct);
                    }
                }
            }
        }, ct);

        await Task.CompletedTask;
    }
}

public sealed record NotificacionEnviada(
    Guid CoordinadorId,
    string NombrePrograma,
    string AccionRequerida,
    DateTimeOffset FechaEnvio);
