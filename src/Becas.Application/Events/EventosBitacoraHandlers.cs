using Becas.Application.Abstractions;
using Becas.Application.Programas.Abstractions;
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

/// <summary>
/// HU-27: registra en bitácora ConfiguracionDeProgramaGuardada con los apartados modificados (RN-03).
/// </summary>
public sealed class ConfiguracionDeProgramaGuardadaBitacoraHandler
    : INotificationHandler<DomainEventNotification<ConfiguracionDeProgramaGuardada>>
{
    private readonly IBitacora _bitacora;

    public ConfiguracionDeProgramaGuardadaBitacoraHandler(IBitacora bitacora)
    {
        _bitacora = bitacora;
    }

    public async Task Handle(DomainEventNotification<ConfiguracionDeProgramaGuardada> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(ConfiguracionDeProgramaGuardada),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new { ev.ProgramaId, ev.ApartadosModificados }), ct);
    }
}

/// <summary>
/// HU-27: registra en bitácora ConfiguracionDeProgramaEnviada (cambio a Pendiente de aprobación, RN-03).
/// </summary>
public sealed class ConfiguracionDeProgramaEnviadaBitacoraHandler
    : INotificationHandler<DomainEventNotification<ConfiguracionDeProgramaEnviada>>
{
    private readonly IBitacora _bitacora;

    public ConfiguracionDeProgramaEnviadaBitacoraHandler(IBitacora bitacora)
    {
        _bitacora = bitacora;
    }

    public async Task Handle(DomainEventNotification<ConfiguracionDeProgramaEnviada> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(ConfiguracionDeProgramaEnviada),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new { ev.ProgramaId, EstadoAnterior = "EnConfiguracion", EstadoNuevo = "PendienteDeAprobacion" }), ct);
    }
}

/// <summary>
/// HU-27 (CA-27.1): avisa a la Dirección que hay un programa pendiente de aprobación.
/// Una falla del aviso no se propaga: no revierte el envío; el adaptador reintenta en segundo plano.
/// </summary>
public sealed class ConfiguracionDeProgramaEnviadaNotificacionHandler
    : INotificationHandler<DomainEventNotification<ConfiguracionDeProgramaEnviada>>
{
    private readonly IProgramaRepository _programas;
    private readonly INotificador _notificador;

    public ConfiguracionDeProgramaEnviadaNotificacionHandler(IProgramaRepository programas, INotificador notificador)
    {
        _programas = programas;
        _notificador = notificador;
    }

    public async Task Handle(DomainEventNotification<ConfiguracionDeProgramaEnviada> notif, CancellationToken ct)
    {
        try
        {
            var programa = await _programas.ObtenerPorIdAsync(notif.DomainEvent.ProgramaId, ct);
            await _notificador.NotificarDireccionAsync(
                notif.DomainEvent.ProgramaId,
                programa?.Nombre.Valor ?? string.Empty,
                "Revisar el programa pendiente de aprobación y aprobarlo o devolverlo (HU-28).",
                ct);
        }
        catch (Exception)
        {
            // La notificación no forma parte de la decisión de negocio.
        }
    }
}
