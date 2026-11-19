using Becas.Application.Abstractions;
using Becas.Domain.Programas.Events;
using Becas.Domain.Shared;
using MediatR;

namespace Becas.Application.Events;

/// <summary>
/// Envoltorio para despachar eventos de dominio a través de MediatR (2.6.1).
/// </summary>
public sealed record DomainEventNotification<TDomainEvent>(
    TDomainEvent DomainEvent,
    Guid ActorId,
    string ActorRol,
    string Justificacion) : INotification where TDomainEvent : DomainEvent;

/// <summary>
/// Registra en bitácora el evento ProgramaDeBecaRegistrado (2.6.1, RN-03).
/// </summary>
public sealed class ProgramaDeBecaRegistradoBitacoraHandler
    : INotificationHandler<DomainEventNotification<ProgramaDeBecaRegistrado>>
{
    private readonly IBitacora _bitacora;

    public ProgramaDeBecaRegistradoBitacoraHandler(IBitacora bitacora)
    {
        _bitacora = bitacora;
    }

    public async Task Handle(DomainEventNotification<ProgramaDeBecaRegistrado> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(ProgramaDeBecaRegistrado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new { ev.ProgramaId, ev.CoordinadorId }), ct);
    }
}

/// <summary>
/// Registra en bitácora el evento ProgramaDeBecaModificado (2.6.1, RN-03).
/// </summary>
public sealed class ProgramaDeBecaModificadoBitacoraHandler
    : INotificationHandler<DomainEventNotification<ProgramaDeBecaModificado>>
{
    private readonly IBitacora _bitacora;

    public ProgramaDeBecaModificadoBitacoraHandler(IBitacora bitacora)
    {
        _bitacora = bitacora;
    }

    public async Task Handle(DomainEventNotification<ProgramaDeBecaModificado> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(ProgramaDeBecaModificado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new { ev.ProgramaId, ev.NombreAnterior, ev.NombreNuevo }), ct);
    }
}

/// <summary>
/// Registra en bitácora el evento CoordinadorDeProgramaAsignado (2.6.1, RN-03).
/// </summary>
public sealed class CoordinadorDeProgramaAsignadoBitacoraHandler
    : INotificationHandler<DomainEventNotification<CoordinadorDeProgramaAsignado>>
{
    private readonly IBitacora _bitacora;

    public CoordinadorDeProgramaAsignadoBitacoraHandler(IBitacora bitacora)
    {
        _bitacora = bitacora;
    }

    public async Task Handle(DomainEventNotification<CoordinadorDeProgramaAsignado> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(CoordinadorDeProgramaAsignado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new { ev.ProgramaId, ev.CoordinadorAnteriorId, ev.CoordinadorNuevoId }), ct);
    }
}
