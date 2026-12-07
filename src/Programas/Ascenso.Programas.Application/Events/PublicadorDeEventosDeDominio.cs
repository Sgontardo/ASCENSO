using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Events;

/// <summary>
/// Publica en proceso (MediatR) los eventos que registró un agregado, envueltos en
/// <see cref="DomainEventNotification{TDomainEvent}"/> con el actor y la justificación, y luego los limpia.
/// Se invoca dentro del handler, así que corre dentro de <c>TransaccionBehavior</c>: si un manejador de
/// bitácora falla, el cambio no se confirma (RN-03). Lo usan los casos de uso de la HU-27.
/// </summary>
public static class PublicadorDeEventosDeDominio
{
    public static async Task PublicarAsync(
        IPublisher publisher,
        IUsuarioActual actual,
        AggregateRoot agregado,
        string justificacion,
        CancellationToken ct,
        Func<DomainEvent, DomainEvent>? completarEvento = null)
    {
        foreach (var registrado in agregado.EventosDominio.ToList())
        {
            var evento = completarEvento?.Invoke(registrado) ?? registrado;
            var tipoNotificacion = typeof(DomainEventNotification<>).MakeGenericType(evento.GetType());
            var notificacion = Activator.CreateInstance(tipoNotificacion, evento, actual.UsuarioId, actual.Rol, justificacion)!;
            await publisher.Publish(notificacion, ct);
        }

        agregado.LimpiarEventos();
    }
}
