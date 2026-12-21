namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

/// <summary>Fila persistida en la tabla <c>becas</c> con token de concurrencia optimista <c>xmin</c>.</summary>
public sealed class BecaFila
{
    public Guid Id { get; set; }
    public Guid OfertaId { get; set; }
    public Guid BecarioId { get; set; }
    public Guid PersonaId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid UniversidadId { get; set; }
    public string PeriodoActual { get; set; } = string.Empty;
    public Guid PeriodoAcademicoId { get; set; }
    public decimal MontoAprobadoDelPeriodo { get; set; }
    public string Moneda { get; set; } = "USD";
    public int DuracionEnPeriodos { get; set; }
    public bool CompromisoExigido { get; set; }
    public bool CompromisoAprobado { get; set; }
    public string Estado { get; set; } = string.Empty;
    public int PeriodosCubiertos { get; set; }
    public string? CierreDeRenovacion { get; set; }
    public long? VersionFinanciera { get; set; }
    public Guid? SuspensionId { get; set; }
    public string? TipoSuspension { get; set; }
    public string? MotivoSuspension { get; set; }
    public string? AccionEsperada { get; set; }
    public DateOnly? FechaDeRevision { get; set; }
    public DateOnly? FinDePausa { get; set; }
    public Guid? ActorSuspension { get; set; }
    public DateTimeOffset? SuspendidaEn { get; set; }
    public long VersionDeEstado { get; set; }
    public uint Xmin { get; set; }
}

/// <summary>Fila inmutable de auditoría en la tabla <c>bitacora</c> (protegida por disparador contra UPDATE/DELETE).</summary>
public sealed class BitacoraFila
{
    public Guid Id { get; set; }
    public Guid EventoId { get; set; }
    public Guid AgregadoId { get; set; }
    public string TipoDeEvento { get; set; } = string.Empty;
    public Guid ActorId { get; set; }
    public string ActorRol { get; set; } = string.Empty;
    public string Justificacion { get; set; } = string.Empty;
    public DateTimeOffset OcurridoEn { get; set; }
    public DateTimeOffset RegistradoEn { get; set; }
    public string Datos { get; set; } = "{}";
}

/// <summary>Mensaje de integración pendiente o despachado en la tabla <c>outbox_mensajes</c>.</summary>
public sealed class OutboxMensajeFila
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Origen { get; set; } = string.Empty;
    public DateTimeOffset OcurridoEn { get; set; }
    public string? Correlacion { get; set; }
    public string Contenido { get; set; } = "{}";
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset? ProcesadoEn { get; set; }
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
}

/// <summary>Registro de deduplicación de eventos entrantes en la tabla <c>eventos_procesados</c>.</summary>
public sealed class EventoProcesadoFila
{
    public string Manejador { get; set; } = string.Empty;
    public Guid EventoId { get; set; }
    public DateTimeOffset ProcesadoEn { get; set; }
}
public sealed class VentanaDeRenovacionFila
{
    public Guid ProgramaId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public Guid EventoId { get; set; }
    public required string Periodo { get; set; }
    public DateTimeOffset Desde { get; set; }
    public DateTimeOffset Hasta { get; set; }
    public long Version { get; set; }
}

public sealed class RenovacionFila
{
    public string? Decision { get; set; }
    public decimal? UltimoDisponibleInformado { get; set; }
    public DateTimeOffset? DisponibleConsultadoEn { get; set; }
    public Guid? OperacionDeLiberacionId { get; set; }
    public DateTimeOffset? ProximaLiberacionEn { get; set; }
    public int IntentosDeLiberacion { get; set; }
    public DateTimeOffset? LiberadaEn { get; set; }
    public decimal? MontoLiberado { get; set; }
    public string? UltimoErrorDeLiberacion { get; set; }
    public string ResultadoDeReserva { get; set; } = "ReservaSolicitada";
    public Guid? CoordinadorId { get; set; }
    public Guid? OperacionDeReservaId { get; set; }
    public int IntentosDeReserva { get; set; }
    public DateTimeOffset? ProximoIntentoEn { get; set; }
    public DateTimeOffset? ReservaEnProcesoHasta { get; set; }
    public string? UltimoErrorDeReserva { get; set; }
    public Guid Id { get; set; }
    public Guid BecaId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public required string Periodo { get; set; }
    public decimal? Monto { get; set; }
    public string? Moneda { get; set; }
    public Guid? ReservaId { get; set; }
    public required string Estado { get; set; }
}
