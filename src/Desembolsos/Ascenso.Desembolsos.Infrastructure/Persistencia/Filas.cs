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
