using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Events;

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
            Datos: new { Id = ev.ProgramaId, ev.Nombre, ev.PeriodoInicioId, ev.Cobertura, ev.Cupo, ev.PresupuestoTotal, ev.CoordinadorId }), ct);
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
            Datos: new { ev.NombreAnterior, ev.NombreNuevo, ev.CupoAnterior, Cupo = ev.CupoNuevo }), ct);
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
            Datos: new { CoordinadorAnterior = ev.CoordinadorAnteriorId, CoordinadorNuevo = ev.CoordinadorNuevoId }), ct);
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

/// <summary>
/// HU-28: registra en bitácora ProgramaDeBecaAprobado con versión revisada y estados (RN-03, spec §5).
/// La justificación es el comentario de la Dirección o un texto estándar.
/// </summary>
public sealed class ProgramaDeBecaAprobadoBitacoraHandler
    : INotificationHandler<DomainEventNotification<ProgramaDeBecaAprobado>>
{
    private readonly IBitacora _bitacora;

    public ProgramaDeBecaAprobadoBitacoraHandler(IBitacora bitacora) => _bitacora = bitacora;

    public async Task Handle(DomainEventNotification<ProgramaDeBecaAprobado> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(ProgramaDeBecaAprobado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new
            {
                ev.ProgramaId,
                ev.VersionRevisada,
                EstadoAnterior = "PendienteDeAprobacion",
                EstadoNuevo = "Vigente",
                ev.Comentario
            }), ct);
    }
}

/// <summary>
/// HU-28: registra en bitácora ProgramaDeBecaDevuelto; la justificación son las observaciones (spec §5).
/// </summary>
public sealed class ProgramaDeBecaDevueltoBitacoraHandler
    : INotificationHandler<DomainEventNotification<ProgramaDeBecaDevuelto>>
{
    private readonly IBitacora _bitacora;

    public ProgramaDeBecaDevueltoBitacoraHandler(IBitacora bitacora) => _bitacora = bitacora;

    public async Task Handle(DomainEventNotification<ProgramaDeBecaDevuelto> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        await _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(ProgramaDeBecaDevuelto),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new
            {
                ev.ProgramaId,
                ev.VersionRevisada,
                EstadoAnterior = "PendienteDeAprobacion",
                EstadoNuevo = "EnConfiguracion",
                ev.Observaciones
            }), ct);
    }
}

/// <summary>
/// HU-28 (CA-28.1): avisa al Coordinador responsable que el programa está Vigente y ya puede publicar convocatorias.
/// Una falla del aviso no se propaga: la decisión ya está tomada y el adaptador reintenta en segundo plano.
/// </summary>
public sealed class ProgramaDeBecaAprobadoNotificacionHandler
    : INotificationHandler<DomainEventNotification<ProgramaDeBecaAprobado>>
{
    private readonly IProgramaRepository _programas;
    private readonly INotificador _notificador;

    public ProgramaDeBecaAprobadoNotificacionHandler(IProgramaRepository programas, INotificador notificador)
    {
        _programas = programas;
        _notificador = notificador;
    }

    public async Task Handle(DomainEventNotification<ProgramaDeBecaAprobado> notif, CancellationToken ct)
    {
        try
        {
            var programa = await _programas.ObtenerPorIdAsync(notif.DomainEvent.ProgramaId, ct);
            await _notificador.NotificarCoordinadorAsync(
                notif.DomainEvent.CoordinadorId,
                programa?.Nombre.Valor ?? string.Empty,
                "El programa fue aprobado y está Vigente: ya puede publicar convocatorias (HU-03).",
                ct);
        }
        catch (Exception)
        {
            // La notificación no forma parte de la decisión de negocio.
        }
    }
}

/// <summary>
/// HU-28 (CA-28.2): envía al Coordinador responsable las observaciones de la devolución.
/// Una falla del aviso no se propaga.
/// </summary>
public sealed class ProgramaDeBecaDevueltoNotificacionHandler
    : INotificationHandler<DomainEventNotification<ProgramaDeBecaDevuelto>>
{
    private readonly IProgramaRepository _programas;
    private readonly INotificador _notificador;

    public ProgramaDeBecaDevueltoNotificacionHandler(IProgramaRepository programas, INotificador notificador)
    {
        _programas = programas;
        _notificador = notificador;
    }

    public async Task Handle(DomainEventNotification<ProgramaDeBecaDevuelto> notif, CancellationToken ct)
    {
        try
        {
            var programa = await _programas.ObtenerPorIdAsync(notif.DomainEvent.ProgramaId, ct);
            await _notificador.NotificarCoordinadorAsync(
                notif.DomainEvent.CoordinadorId,
                programa?.Nombre.Valor ?? string.Empty,
                $"La Dirección devolvió la configuración con observaciones: {notif.DomainEvent.Observaciones}. Corríjala y vuelva a enviarla (HU-27).",
                ct);
        }
        catch (Exception)
        {
            // La notificación no forma parte de la decisión de negocio.
        }
    }
}

// ── HU-29: donantes y aportes. Sin datos personales: el donante se identifica por su id (spec, "Bitácora sin notificaciones"). ──

/// <summary>HU-29: alta de donante (solo id y tipo).</summary>
public sealed class DonanteRegistradoBitacoraHandler
    : INotificationHandler<DomainEventNotification<Ascenso.Programas.Domain.Donantes.Events.DonanteRegistrado>>
{
    private readonly IBitacora _bitacora;

    public DonanteRegistradoBitacoraHandler(IBitacora bitacora) => _bitacora = bitacora;

    public Task Handle(DomainEventNotification<Ascenso.Programas.Domain.Donantes.Events.DonanteRegistrado> notif, CancellationToken ct)
        => _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(Ascenso.Programas.Domain.Donantes.Events.DonanteRegistrado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: notif.DomainEvent.OcurridoEn,
            AgregadoId: notif.DomainEvent.DonanteId,
            Justificacion: notif.Justificacion,
            Datos: new { notif.DomainEvent.DonanteId, Tipo = notif.DomainEvent.Tipo.ToString() }), ct);
}

/// <summary>HU-29 FA-6: cambio de contacto; solo los nombres de los campos que cambiaron.</summary>
public sealed class DonanteActualizadoBitacoraHandler
    : INotificationHandler<DomainEventNotification<Ascenso.Programas.Domain.Donantes.Events.DonanteActualizado>>
{
    private readonly IBitacora _bitacora;

    public DonanteActualizadoBitacoraHandler(IBitacora bitacora) => _bitacora = bitacora;

    public Task Handle(DomainEventNotification<Ascenso.Programas.Domain.Donantes.Events.DonanteActualizado> notif, CancellationToken ct)
        => _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(Ascenso.Programas.Domain.Donantes.Events.DonanteActualizado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: notif.DomainEvent.OcurridoEn,
            AgregadoId: notif.DomainEvent.DonanteId,
            Justificacion: notif.Justificacion,
            Datos: new { notif.DomainEvent.DonanteId, notif.DomainEvent.CamposModificados }), ct);
}

/// <summary>HU-29 FA-5: desactivación del donante.</summary>
public sealed class DonanteDesactivadoBitacoraHandler
    : INotificationHandler<DomainEventNotification<Ascenso.Programas.Domain.Donantes.Events.DonanteDesactivado>>
{
    private readonly IBitacora _bitacora;

    public DonanteDesactivadoBitacoraHandler(IBitacora bitacora) => _bitacora = bitacora;

    public Task Handle(DomainEventNotification<Ascenso.Programas.Domain.Donantes.Events.DonanteDesactivado> notif, CancellationToken ct)
        => _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(Ascenso.Programas.Domain.Donantes.Events.DonanteDesactivado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: notif.DomainEvent.OcurridoEn,
            AgregadoId: notif.DomainEvent.DonanteId,
            Justificacion: notif.Justificacion,
            Datos: new { notif.DomainEvent.DonanteId, EstadoNuevo = "Inactivo" }), ct);
}

/// <summary>HU-29 CA-29.2: aporte registrado (donante, periodo, monto y total resultante).</summary>
public sealed class AporteRegistradoBitacoraHandler : INotificationHandler<DomainEventNotification<AporteRegistrado>>
{
    private readonly IBitacora _bitacora;

    public AporteRegistradoBitacoraHandler(IBitacora bitacora) => _bitacora = bitacora;

    public Task Handle(DomainEventNotification<AporteRegistrado> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        return _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(AporteRegistrado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: notif.Justificacion,
            Datos: new { ev.ProgramaId, ev.AporteId, ev.DonanteId, ev.PeriodoAcademicoId, ev.Monto, ev.PresupuestoTotal }), ct);
    }
}

/// <summary>HU-29 FA-4: ajuste de un aporte; la justificación de la bitácora es la del ajuste.</summary>
public sealed class AporteAjustadoBitacoraHandler : INotificationHandler<DomainEventNotification<AporteAjustado>>
{
    private readonly IBitacora _bitacora;

    public AporteAjustadoBitacoraHandler(IBitacora bitacora) => _bitacora = bitacora;

    public Task Handle(DomainEventNotification<AporteAjustado> notif, CancellationToken ct)
    {
        var ev = notif.DomainEvent;
        return _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: nameof(AporteAjustado),
            ActorId: notif.ActorId,
            ActorRol: notif.ActorRol,
            FechaHora: ev.OcurridoEn,
            AgregadoId: ev.ProgramaId,
            Justificacion: ev.Justificacion,
            Datos: new { ev.ProgramaId, ev.AjusteId, ev.AporteOriginalId, ev.Monto, ev.PresupuestoTotal }), ct);
    }
}
