using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Notificaciones;

// Eventos de las notificaciones (docs/ddd/area-6/15-eventos-de-dominio.md). No llevan el correo ni el texto: solo lo
// necesario para la bitácora técnica y el empuje en tiempo real.

/// <summary>Se creó una notificación para un destinatario; se empuja a su centro si está conectado (CA-62.4).</summary>
public sealed record NotificacionCreada(
    NotificacionId NotificacionId, UsuarioId DestinatarioId, string Tipo, Guid EventoOrigenId, bool TieneCorreo,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Una entrega se envió (registro técnico).</summary>
public sealed record NotificacionEnviada(
    NotificacionId NotificacionId, UsuarioId DestinatarioId, Canal Canal, int Intentos, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

/// <summary>Una entrega falló al agotar los reintentos (HU-62 FA-1, registro técnico). El hecho de origen no cambia.</summary>
public sealed record NotificacionFallida(
    NotificacionId NotificacionId, UsuarioId DestinatarioId, Canal Canal, int Intentos, string Error,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
