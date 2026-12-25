using System.Text.Json;

namespace Ascenso.Demo.Areas67;

public sealed class ManifiestoAreas67
{
    public CalendarioManifiesto Calendario { get; set; } = new();
    public ComunicacionesManifiesto Comunicaciones { get; set; } = new();
    public ReporteriaManifiesto Reporteria { get; set; } = new();

    public static ManifiestoAreas67 Cargar(string? ruta = null)
    {
        var rutaFinal = ruta ?? BuscarArchivo();
        if (!File.Exists(rutaFinal))
            throw new FileNotFoundException("No se encontró el manifiesto areas6-7-demo.json.", rutaFinal);
        var opciones = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<ManifiestoAreas67>(File.ReadAllText(rutaFinal), opciones)
               ?? throw new InvalidOperationException("El manifiesto areas6-7-demo.json está vacío.");
    }

    private static string BuscarArchivo()
    {
        var enSalida = Path.Combine(AppContext.BaseDirectory, "areas6-7-demo.json");
        if (File.Exists(enSalida)) return enSalida;
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null)
        {
            var candidato = Path.Combine(directorio.FullName, "deploy", "demo", "datos", "areas6-7-demo.json");
            if (File.Exists(candidato)) return candidato;
            directorio = directorio.Parent;
        }
        return enSalida;
    }
}

public sealed class CalendarioManifiesto
{
    public PeriodoCalendarioManifiesto Actual { get; set; } = new();
    public PeriodoCalendarioManifiesto Futuro { get; set; } = new();
}

public sealed class PeriodoCalendarioManifiesto
{
    public int NumeroReservado { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public int InicioDias { get; set; }
    public int FinDias { get; set; }
}

public sealed class ComunicacionesManifiesto
{
    public PoliticaManifiesto Politica { get; set; } = new();
    public List<NotificacionManifiesto> Notificaciones { get; set; } = new();
    public ConsultaManifiesto Consulta { get; set; } = new();
}

public sealed class PoliticaManifiesto
{
    public List<int> AntelacionesDias { get; set; } = new();
    public List<int> AntelacionesDelComiteHoras { get; set; } = new();
    public int DiasSinRespuesta { get; set; } = 2;
}

public sealed class NotificacionManifiesto
{
    public int NumeroReservado { get; set; }
    public int EventoNumero { get; set; }
    public string EventoNombre { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public string Destinatario { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string QueOcurrio { get; set; } = string.Empty;
    public string? Accion { get; set; }
    public int? FechaLimiteDias { get; set; }
    public string Enlace { get; set; } = string.Empty;
    public int Dias { get; set; }
    public bool Leida { get; set; }
    public bool Sms { get; set; }
}

public sealed class ConsultaManifiesto
{
    public int NumeroReservado { get; set; }
    public int MensajeNumero { get; set; }
    public int ExpedienteNumero { get; set; }
    public int PersonaNumero { get; set; }
    public string Asunto { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public int Dias { get; set; }
}

public sealed class ReporteriaManifiesto
{
    public DonanteProyectadoManifiesto Donante { get; set; } = new();
    public AporteProyectadoManifiesto Aporte { get; set; } = new();
    public PresupuestoProyectadoManifiesto Presupuesto { get; set; } = new();
    public List<BecaProyectadaManifiesto> Becas { get; set; } = new();
    public List<BecarioProyectadoManifiesto> Becarios { get; set; } = new();
    public List<DesembolsoProyectadoManifiesto> Desembolsos { get; set; } = new();
    public List<PostulacionProyectadaManifiesto> Postulaciones { get; set; } = new();
    public Guid CicloId { get; set; }
    public Guid UniversidadId { get; set; }
    public Guid CarreraId { get; set; }
    public List<RiesgoProyectadoManifiesto> Riesgos { get; set; } = new();
    public ConsentimientoManifiesto Consentimiento { get; set; } = new();
    public List<BitacoraManifiesto> Bitacora { get; set; } = new();
}

public sealed class DonanteProyectadoManifiesto
{
    public Guid DonanteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
}

public sealed class AporteProyectadoManifiesto
{
    public Guid AporteId { get; set; }
    public Guid DonanteId { get; set; }
    public decimal Monto { get; set; }
    public int Dias { get; set; }
}

public sealed class PresupuestoProyectadoManifiesto
{
    public decimal Total { get; set; }
    public decimal Comprometido { get; set; }
    public decimal Desembolsado { get; set; }
    public decimal Disponible { get; set; }
    public int Dias { get; set; }
}

public sealed class BecaProyectadaManifiesto
{
    public Guid BecaId { get; set; }
    public Guid OfertaId { get; set; }
    public Guid BecarioId { get; set; }
    public string Estado { get; set; } = "Otorgada";
    public int OtorgadaDias { get; set; }
}

public sealed class BecarioProyectadoManifiesto
{
    public Guid BecarioId { get; set; }
    public string Usuario { get; set; } = "becario";
    public Guid? PostulanteId { get; set; }
    public string? Nombre { get; set; }
}

public sealed class DesembolsoProyectadoManifiesto
{
    public Guid DesembolsoId { get; set; }
    public Guid BecaId { get; set; }
    public decimal Monto { get; set; }
    public string Moneda { get; set; } = "USD";
    public string Referencia { get; set; } = string.Empty;
    public string DestinatarioTipo { get; set; } = string.Empty;
    public Guid DestinatarioId { get; set; }
    public string? CuentaEnmascarada { get; set; }
    public int PagadoDias { get; set; }
    public decimal MontoDevuelto { get; set; }
    public int? DevueltoDias { get; set; }
}

public sealed class PostulacionProyectadaManifiesto
{
    public Guid PostulacionId { get; set; }
    public string Estado { get; set; } = string.Empty;
    public int Dias { get; set; }
}

public sealed class RiesgoProyectadoManifiesto
{
    public Guid BecaId { get; set; }
    public bool PermanenciaIncumplida { get; set; }
    public bool CompromisoVencido { get; set; }
    public bool ReporteVencido { get; set; }
}

public sealed class ConsentimientoManifiesto
{
    public Guid BecaId { get; set; }
    public Guid BecarioId { get; set; }
    public List<string> Datos { get; set; } = new();
    public string? Testimonio { get; set; }
    public int Dias { get; set; }
}

public sealed class BitacoraManifiesto
{
    public int NumeroReservado { get; set; }
    public string Origen { get; set; } = string.Empty;
    public int Dias { get; set; }
    public string ActorTipo { get; set; } = "Sistema";
    public string? ActorUsuario { get; set; }
    public string ActorRol { get; set; } = string.Empty;
    public string? ActorNombre { get; set; }
    public string Accion { get; set; } = string.Empty;
    public string EntidadTipo { get; set; } = string.Empty;
    public string EntidadId { get; set; } = string.Empty;
    public Guid? PersonaAfectadaId { get; set; }
    public string? EstadoAnterior { get; set; }
    public string? EstadoNuevo { get; set; }
    public string? Justificacion { get; set; }
    public string Datos { get; set; } = "{}";
    public string Correlacion { get; set; } = string.Empty;
}
