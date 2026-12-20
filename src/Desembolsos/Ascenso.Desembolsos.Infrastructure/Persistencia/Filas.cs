namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class DatosDePagoFila
{
    public Guid BecarioId { get; set; }
    public string Banco { get; set; } = "";
    public string TipoDeCuenta { get; set; } = "";
    public string NumeroCifrado { get; set; } = "";
    public string UltimosCuatro { get; set; } = "";
    public string TitularNombre { get; set; } = "";
    public string TitularIdentificacion { get; set; } = "";
    public bool TitularTerceroConfirmado { get; set; }
    public string? IdentificacionDelBecario { get; set; }
    public DateTimeOffset RegistradoEn { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}

public sealed class DatosDePagoHistorialFila
{
    public Guid Id { get; set; }
    public Guid BecarioId { get; set; }
    public string Banco { get; set; } = "";
    public string TipoDeCuenta { get; set; } = "";
    public string NumeroCifrado { get; set; } = "";
    public string UltimosCuatro { get; set; } = "";
    public string TitularNombre { get; set; } = "";
    public string TitularIdentificacion { get; set; } = "";
    public bool TitularTerceroConfirmado { get; set; }
    public DateTimeOffset VigenteDesde { get; set; }
    public DateTimeOffset VigenteHasta { get; set; }
}

public sealed class ReglaDeCuentaFila
{
    public string Banco { get; set; } = "";
    public int Longitud { get; set; }
    public string? PatronRegex { get; set; }
}

public sealed class BitacoraFila
{
    public Guid Id { get; set; }
    public string Evento { get; set; } = "";
    public Guid ActorId { get; set; }
    public string ActorRol { get; set; } = "";
    public Guid? BecarioId { get; set; }
    public string DatosJson { get; set; } = "{}";
    public DateTimeOffset OcurridoEn { get; set; }
    public string CorrelacionId { get; set; } = "";
}

public sealed class OutboxFila
{
    public Guid? ReservaId { get; set; }
    public DateTimeOffset? ReservadoHasta { get; set; }
    public Guid Id { get; set; }
    public string TipoEvento { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset? ProcesadoEn { get; set; }
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
}

public sealed class EventoProcesadoFila
{
    public string Manejador { get; set; } = "";
    public Guid EventoId { get; set; }
    public DateTimeOffset ProcesadoEn { get; set; }
}

public sealed class CalendarioFila
{
    public Guid CalendarioId { get; set; }
    public Guid BecaId { get; set; }
    public Guid BecarioId { get; set; }
    public string Periodo { get; set; } = "";
    public int PeriodoAnio { get; set; }
    public int PeriodoNumero { get; set; }
    public string Modalidad { get; set; } = "";
    public decimal MontoAprobado { get; set; }
    public string Moneda { get; set; } = "";
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}

public sealed class DesembolsoFila
{
    public Guid DesembolsoId { get; set; }
    public Guid CalendarioId { get; set; }
    public decimal Monto { get; set; }
    public DateOnly FechaProgramada { get; set; }
    public string DestinatarioTipo { get; set; } = "";
    public Guid DestinatarioId { get; set; }
    public string Estado { get; set; } = "";
    public Guid? DesembolsoOrigenId { get; set; }
    public bool EsRemanenteParcial { get; set; }
    public DateTimeOffset? ConfirmadoEn { get; set; }
    public DateOnly? PagoFecha { get; set; }
    public decimal? PagoMonto { get; set; }
    public string? PagoMoneda { get; set; }
    public string? PagoMetodo { get; set; }
    public string? PagoReferencia { get; set; }
    public string? PagoDestinatarioTipo { get; set; }
    public Guid? PagoDestinatarioId { get; set; }
    public string? PagoCuentaDestinoEnmascarada { get; set; }
    public DateOnly? FallaFecha { get; set; }
    public string? FallaMotivo { get; set; }
    public DateTimeOffset? FallidoEn { get; set; }
    public DateOnly? DevolucionFecha { get; set; }
    public decimal? DevolucionMonto { get; set; }
    public string? DevolucionMoneda { get; set; }
    public string? DevolucionMotivo { get; set; }
    public string? DevolucionReferencia { get; set; }
    public DateTimeOffset? DevueltoEn { get; set; }
    public string? CausaDeCancelacion { get; set; }
    public DateTimeOffset? CanceladoEn { get; set; }
}

public sealed class ConciliacionDePagoFila
{
    public Guid Id { get; set; }
    public Guid BecaId { get; set; }
    public Guid BecarioId { get; set; }
    public Guid DesembolsoId { get; set; }
    public decimal Monto { get; set; }
    public string Moneda { get; set; } = "";
    public string EstadoDeLaBeca { get; set; } = "";
    public DateTimeOffset InstanteDelCambio { get; set; }
    public DateTimeOffset ConfirmadoEn { get; set; }
    public DateTimeOffset DetectadaEn { get; set; }
    public bool Pendiente { get; set; }
}

public sealed class SuspensionPendienteFila
{
    public Guid EventoId { get; set; }
    public Guid BecaId { get; set; }
    public long VersionDeEstado { get; set; }
    public string Contenido { get; set; } = string.Empty;
    public string Diagnostico { get; set; } = "HU45.PredecesorPendiente";
}

public sealed class BecaParaPagosFila
{
    public long? VersionFinanciera { get; set; }
    public string? Suspension { get; set; }
    public Guid BecaId { get; set; }
    public Guid BecarioId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid? UniversidadId { get; set; }
    public string Estado { get; set; } = "";
    public decimal MontoAprobadoDelPeriodo { get; set; }
    public string Moneda { get; set; } = "";
    public string Periodo { get; set; } = "";
    public int PeriodoAnio { get; set; }
    public int PeriodoNumero { get; set; }
    public bool CompromisoExigido { get; set; }
    public bool CompromisoAprobado { get; set; }
    public long VersionDeEstado { get; set; }
    public DateTimeOffset ActualizadaEn { get; set; }
}
