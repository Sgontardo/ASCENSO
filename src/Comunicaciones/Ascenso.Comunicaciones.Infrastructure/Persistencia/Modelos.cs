namespace Ascenso.Comunicaciones.Infrastructure.Persistencia;

/// <summary>
/// Fila de la bitácora local del servicio: una por evento de dominio, escrita en la misma transacción que la
/// decisión. Viaja después por el outbox hacia Auditoría (DDD del proyecto §7.3).
/// </summary>
public sealed class RegistroDeBitacora
{
    public long Id { get; set; }
    public Guid EventoId { get; set; }
    public string Evento { get; set; } = string.Empty;
    public string Agregado { get; set; } = string.Empty;
    public Guid ActorId { get; set; }
    public string ActorRol { get; set; } = string.Empty;
    public string Datos { get; set; } = "{}";
    public DateTimeOffset OcurridoEn { get; set; }
    public DateTimeOffset RegistradoEn { get; set; }
    public string Correlacion { get; set; } = string.Empty;
}

/// <summary>
/// Mensaje de integración pendiente de entregar (Transactional Outbox). Se escribe en la misma transacción que
/// el cambio y lo entrega el despachador.
/// </summary>
public sealed class MensajeDeOutbox
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Contenido { get; set; } = "{}";
    public DateTimeOffset OcurridoEn { get; set; }
    public DateTimeOffset? ProcesadoEn { get; set; }
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
    public string Correlacion { get; set; } = string.Empty;
}

/// <summary>
/// Evento de integración recibido de otro servicio por <c>POST /internos/eventos</c> (sobre común del Área 2).
/// Se guarda tal cual, una sola vez por <c>EventoId</c>, para procesarlo después (Inbox).
/// </summary>
public sealed class EventoRecibido
{
    public Guid EventoId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Origen { get; set; } = string.Empty;
    public DateTimeOffset? OcurridoEn { get; set; }
    public string Correlacion { get; set; } = string.Empty;
    public string Contenido { get; set; } = "{}";
    public DateTimeOffset RecibidoEn { get; set; }
    public DateTimeOffset? ProcesadoEn { get; set; }
}
