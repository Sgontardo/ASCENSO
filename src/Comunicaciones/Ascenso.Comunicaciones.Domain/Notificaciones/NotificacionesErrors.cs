using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Notificaciones;

/// <summary>Errores esperados de las notificaciones (HU-62), con códigos estables.</summary>
public static class NotificacionesErrors
{
    public static readonly Error DestinatarioRequerido = new("Validacion.Destinatario",
        "La notificación necesita un destinatario con cuenta en la plataforma.");

    public static readonly Error QueOcurrioRequerido = new("Validacion.QueOcurrio",
        "La notificación debe decir qué ocurrió.");

    public static readonly Error ContenidoMuyLargo = new("Validacion.Contenido",
        $"El texto de la notificación admite hasta {ContenidoDeNotificacion.LongitudMaxima} caracteres.");

    public static readonly Error EnlaceInvalido = new("Validacion.Enlace",
        "La notificación debe enlazar a una pantalla de la plataforma (ruta que empieza con /).");

    public static readonly Error AccionConFechaSinDescripcion = new("Validacion.AccionEsperada",
        "Una acción con fecha límite debe decir qué hay que hacer; no puede ser \"Ninguna\".");

    public static readonly Error TipoRequerido = new("Validacion.TipoDeNotificacion",
        "Indique el tipo de notificación del catálogo.");

    public static readonly Error NotificacionNoEncontrado = new("Notificaciones.NotificacionNoEncontrado",
        "No existe esa notificación.");

    public static readonly Error SinEntregaPorCanal = new("Notificaciones.SinEntregaPorCanal",
        "La notificación no tiene entrega por ese canal.");

    public static readonly Error EntregaYaTerminada = new("Notificaciones.EntregaYaTerminada",
        "La entrega por ese canal ya terminó.");
}
