using System.Diagnostics;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using MediatR;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>
/// Implementación del outbox (design decisión 6): traduce el evento y agrega el mensaje al mismo
/// <see cref="BecasDbContext"/>; <c>TransaccionBehavior</c> lo guarda junto con el cambio. Si la operación falla,
/// no queda mensaje. Un evento sin traducción no sale del servicio.
/// </summary>
internal sealed class BandejaDeSalidaEnOutbox : IBandejaDeSalida
{
    private readonly BecasDbContext _db;
    private readonly TraductorDeEventosDeIntegracion _traductor;

    public BandejaDeSalidaEnOutbox(BecasDbContext db, TraductorDeEventosDeIntegracion traductor)
    {
        _db = db;
        _traductor = traductor;
    }

    public Task AgregarAsync(DomainEvent evento, Guid actorId, string actorRol, CancellationToken ct = default)
    {
        var mensaje = _traductor.Traducir(evento, actorId, actorRol);
        if (mensaje is null)
            return Task.CompletedTask;

        _db.Outbox.Add(new MensajeDeOutbox
        {
            Id = Guid.NewGuid(),
            Tipo = mensaje.Tipo,
            OcurridoEn = mensaje.OcurridoEn,
            // Correlación: la traza de la solicitud que originó el cambio (o un id nuevo si no hay traza).
            Correlacion = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"),
            Contenido = mensaje.Contenido
        });
        return Task.CompletedTask;
    }
}

/// <summary>
/// Manejador MediatR que entrega al outbox cada evento publicado por los casos de uso (HU-27 en adelante), junto con
/// los manejadores de bitácora y dentro de la misma transacción. Se registra uno cerrado por cada tipo de evento
/// del dominio (<see cref="DependencyInjection"/>).
/// </summary>
internal sealed class EscritorDeOutbox<TEvento> : INotificationHandler<DomainEventNotification<TEvento>>
    where TEvento : DomainEvent
{
    private readonly IBandejaDeSalida _bandeja;

    public EscritorDeOutbox(IBandejaDeSalida bandeja) => _bandeja = bandeja;

    public Task Handle(DomainEventNotification<TEvento> notificacion, CancellationToken ct)
        => _bandeja.AgregarAsync(notificacion.DomainEvent, notificacion.ActorId, notificacion.ActorRol, ct);
}
