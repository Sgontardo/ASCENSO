using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Infrastructure.Contexto;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Hangfire;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Notificaciones;

/// <summary>Los eventos del catálogo que llegan a la bandeja se convierten en notificaciones (NotificarHito).</summary>
internal sealed class NotificarHitoAlRecibirEvento : IManejadorDeEventoRecibido
{
    private readonly CatalogoDeNotificaciones _catalogo;
    private readonly ISender _sender;

    public NotificarHitoAlRecibirEvento(CatalogoDeNotificaciones catalogo, ISender sender)
    {
        _catalogo = catalogo;
        _sender = sender;
    }

    public bool Atiende(string tipo) => _catalogo.Conoce(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var resultado = await _sender.Send(
            new NotificarHito(evento.EventoId, evento.Tipo, evento.OcurridoEn ?? evento.RecibidoEn, evento.Contenido), ct);
        return resultado.EsExito ? Result.Exito() : resultado.Error;
    }
}

/// <summary>
/// Envía las entregas pendientes en segundo plano (CA-62.2), en la cola "notificaciones", separada de la del resto
/// de los trabajos: un hito masivo no frena a los demás. Cada notificación se envía en su propia transacción.
/// </summary>
public sealed class TrabajoEnviarNotificaciones
{
    public const string Id = "comunicaciones-enviar-notificaciones";
    public const string Cola = "notificaciones";
    public const int TamanoDeLote = 200;

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoEnviarNotificaciones> _logger;

    public TrabajoEnviarNotificaciones(IServiceScopeFactory alcances, ILogger<TrabajoEnviarNotificaciones> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [Queue(Cola)]
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task Ejecutar() => EnviarPendientes();

    /// <summary>Envía un lote; devuelve cuántas notificaciones intentó.</summary>
    public async Task<int> EnviarPendientes(CancellationToken ct = default)
    {
        IReadOnlyList<NotificacionId> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
        {
            var ahora = alcance.ServiceProvider.GetRequiredService<IReloj>().Ahora;
            pendientes = await alcance.ServiceProvider.GetRequiredService<ILecturaDeNotificaciones>()
                .PendientesDeEnvioAsync(ahora, TamanoDeLote, ct);
        }

        foreach (var id in pendientes)
        {
            await using var alcance = _alcances.CreateAsyncScope();
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
            var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new EnviarNotificacion(id.Valor), ct);
            if (resultado.EsFallo)
                _logger.LogWarning("No se pudo registrar el envío de la notificación {NotificacionId}: {Error}", id, resultado.Error);
        }

        return pendientes.Count;
    }
}
