namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

/// <summary>
/// Fila de la bitácora del servicio (RN-03, RF-35, D-A2-03). Solo inserción: un disparador de la base
/// rechaza UPDATE y DELETE. El Área 6 la consolida después para reportes y auditoría.
/// </summary>
public sealed class RegistroDeBitacora
{
    public long Id { get; set; }
    public Guid EventoId { get; set; }
    public string Evento { get; set; } = string.Empty;
    public string Agregado { get; set; } = string.Empty;
    public Guid? ProgramaId { get; set; }
    public Guid ActorId { get; set; }
    public string ActorRol { get; set; } = string.Empty;
    public string Datos { get; set; } = "{}";
    public DateTimeOffset OcurridoEn { get; set; }
    public DateTimeOffset RegistradoEn { get; set; }
    public string Correlacion { get; set; } = string.Empty;
}

/// <summary>
/// Mensaje de integración pendiente de entregar (Transactional Outbox, D-A2-09). Se escribe en la misma
/// transacción que el cambio y lo entrega el despachador.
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

/// <summary>Evento ya procesado por un manejador local (idempotencia).</summary>
public sealed class EventoProcesado
{
    public Guid EventoId { get; set; }
    public string Manejador { get; set; } = string.Empty;
    public DateTimeOffset ProcesadoEn { get; set; }
}
