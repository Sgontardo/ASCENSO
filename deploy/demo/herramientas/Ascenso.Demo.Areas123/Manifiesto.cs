using System.Text.Json;

namespace Ascenso.Demo.Areas123;

public sealed class ManifiestoAreas123
{
    public ProgramaManifiesto Programa { get; set; } = new();
    public Hu02Manifiesto Hu02 { get; set; } = new();
    public DonanteManifiesto Donante { get; set; } = new();
    public AporteManifiesto Aporte { get; set; } = new();
    public UniversidadManifiesto Universidad { get; set; } = new();
    public ConfiguracionManifiesto Configuracion { get; set; } = new();
    public OfertaManifiesto Oferta { get; set; } = new();
    public BecaActivaManifiesto BecaActiva { get; set; } = new();
    public List<CandidatoManifiesto> Candidatos { get; set; } = new();
    public CicloEnCursoManifiesto CicloEnCurso { get; set; } = new();
    public CicloConsolidadoManifiesto CicloConsolidado { get; set; } = new();
    public EvaluacionManifiesto Evaluacion { get; set; } = new();

    public CandidatoManifiesto Candidato(string clave) =>
        Candidatos.SingleOrDefault(c => string.Equals(c.Clave, clave, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"El manifiesto no define el candidato '{clave}'.");

    public PostulacionManifiesto PostulacionEnCurso(string clave) =>
        CicloEnCurso.Postulaciones.SingleOrDefault(p => string.Equals(p.Clave, clave, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"El manifiesto no define la postulación '{clave}' en el ciclo en curso.");

    public PostulacionConsolidadaManifiesto PostulacionConsolidada(string clave) =>
        CicloConsolidado.Postulaciones.SingleOrDefault(p => string.Equals(p.Clave, clave, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"El manifiesto no define la postulación '{clave}' en el ciclo consolidado.");

    public static ManifiestoAreas123 Cargar(string? ruta = null)
    {
        var rutaFinal = ruta ?? BuscarArchivo();
        if (!File.Exists(rutaFinal))
            throw new FileNotFoundException("No se encontró el manifiesto areas1-2-3-demo.json.", rutaFinal);
        var opciones = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<ManifiestoAreas123>(File.ReadAllText(rutaFinal), opciones)
               ?? throw new InvalidOperationException("El manifiesto areas1-2-3-demo.json está vacío.");
    }

    private static string BuscarArchivo()
    {
        var enSalida = Path.Combine(AppContext.BaseDirectory, "areas1-2-3-demo.json");
        if (File.Exists(enSalida)) return enSalida;
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null)
        {
            var candidato = Path.Combine(directorio.FullName, "deploy", "demo", "datos", "areas1-2-3-demo.json");
            if (File.Exists(candidato)) return candidato;
            directorio = directorio.Parent;
        }
        return enSalida;
    }
}

public sealed class Hu02Manifiesto
{
    public string Nombre { get; set; } = string.Empty;
    public int Cupo { get; set; }
    public int AperturaDias { get; set; }
    public int CierreDias { get; set; }
    public int LimiteSubsanacionDias { get; set; }
}

public sealed class ProgramaManifiesto
{
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int Cupo { get; set; }
    public int DuracionEnPeriodos { get; set; }
    public bool PermiteAcumulacion { get; set; }
    public bool ExigeCompromiso { get; set; }
    public CoberturaManifiesto Cobertura { get; set; } = new();
}

public sealed class CoberturaManifiesto
{
    public string Tipo { get; set; } = "Parcial";
    public int? Porcentaje { get; set; }
    public decimal? Monto { get; set; }
}

public sealed class DonanteManifiesto
{
    public string Nombre { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public string Identificacion { get; set; } = string.Empty;
    public string ContactoPersona { get; set; } = string.Empty;
    public string ContactoCorreo { get; set; } = string.Empty;
    public string ContactoTelefono { get; set; } = string.Empty;
}

public sealed class AporteManifiesto
{
    public decimal Monto { get; set; }
    public string Referencia { get; set; } = string.Empty;
}

public sealed class UniversidadManifiesto
{
    public string Nombre { get; set; } = string.Empty;
    public string Identificacion { get; set; } = string.Empty;
    public string ContactoNombre { get; set; } = string.Empty;
    public string ContactoCargo { get; set; } = string.Empty;
    public string ContactoCorreo { get; set; } = string.Empty;
    public string ContactoTelefono { get; set; } = string.Empty;
    public DatosBancariosManifiesto DatosBancarios { get; set; } = new();
    public ConvenioManifiesto Convenio { get; set; } = new();
    public List<CarreraManifiesto> Carreras { get; set; } = new();
    public IntegracionManifiesto Integracion { get; set; } = new();
}

public sealed class DatosBancariosManifiesto
{
    public string Banco { get; set; } = string.Empty;
    public string TipoDeCuenta { get; set; } = string.Empty;
    public string NumeroDeCuenta { get; set; } = string.Empty;
    public string Titular { get; set; } = string.Empty;
}

public sealed class ConvenioManifiesto
{
    public string Resumen { get; set; } = string.Empty;
    public string DocumentoRuta { get; set; } = string.Empty;
    public long DocumentoTamanoEnBytes { get; set; }
    public int VigenciaInicioDias { get; set; }
    public int VigenciaFinDias { get; set; }
}

public sealed class CarreraManifiesto
{
    public string Nombre { get; set; } = string.Empty;
    public decimal Costo { get; set; }
}

public sealed class IntegracionManifiesto
{
    public string UrlDeLaApi { get; set; } = string.Empty;
    public string FormatoDeNotas { get; set; } = string.Empty;
    public decimal? EscalaMinima { get; set; }
    public decimal? EscalaMaxima { get; set; }
}

public sealed class ConfiguracionManifiesto
{
    public decimal PromedioMinimo { get; set; }
    public string TextoDelCompromiso { get; set; } = string.Empty;
    public RenovacionManifiesto Renovacion { get; set; } = new();
    public PlazosManifiesto Plazos { get; set; } = new();
}

public sealed class RenovacionManifiesto
{
    public decimal PromedioMinimo { get; set; }
    public int VentanaDeSolicitudEnDias { get; set; }
    public bool ExcepcionAConclusionAutomatica { get; set; }
}

public sealed class PlazosManifiesto
{
    public int DiasParaResponderOferta { get; set; }
    public int DiasParaEntregarCompromiso { get; set; }
    public int DuracionMaximaDePausaEnDias { get; set; }
    public int DiasParaReporteAcademico { get; set; }
    public int DiasDeAntelacionDeRecordatorios { get; set; }
}

public sealed class OfertaManifiesto
{
    public decimal MontoPorPeriodo { get; set; }
    public int DuracionEnPeriodos { get; set; }
    public List<string> Condiciones { get; set; } = new();
    public int DiasParaResponder { get; set; }
    public string CartaRuta { get; set; } = string.Empty;
    public long CartaTamanoEnBytes { get; set; }
}

public sealed class BecaActivaManifiesto
{
    public string IdentificacionBecario { get; set; } = string.Empty;
    public string NombreBecario { get; set; } = string.Empty;
    public decimal MontoReservado { get; set; }
    public string CompromisoArchivoRuta { get; set; } = string.Empty;
    public long CompromisoArchivoTamanoEnBytes { get; set; }
}

public sealed class CandidatoManifiesto
{
    public string Clave { get; set; } = string.Empty;
    public int NumeroReservado { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool CuentaEsReal { get; set; }
    public string TipoIdentificacion { get; set; } = string.Empty;
    public string NumeroIdentificacion { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public decimal IngresoFamiliar { get; set; }
    public int Integrantes { get; set; }
    public string CondicionAcademica { get; set; } = string.Empty;
}

public sealed class CicloEnCursoManifiesto
{
    public int NumeroReservado { get; set; }
    public string PeriodoActualCodigo { get; set; } = string.Empty;
    public int Cupo { get; set; }
    public int AperturaDias { get; set; }
    public int CierreDias { get; set; }
    public int LimiteSubsanacionDias { get; set; }
    public List<DocumentoManifiesto> Documentos { get; set; } = new();
    public List<PostulacionManifiesto> Postulaciones { get; set; } = new();
}

public sealed class DocumentoManifiesto
{
    public string Tipo { get; set; } = string.Empty;
    public bool Obligatorio { get; set; }
}

public sealed class PostulacionManifiesto
{
    public string Clave { get; set; } = string.Empty;
    public int NumeroReservado { get; set; }
    public string CandidatoClave { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string EscenarioDocumentos { get; set; } = string.Empty;
    public string? Numero { get; set; }
    public string? MotivoNoElegible { get; set; }
    public List<string> DocumentosFaltantes { get; set; } = new();
}

public sealed class CicloConsolidadoManifiesto
{
    public int NumeroReservado { get; set; }
    public string PeriodoAnteriorCodigo { get; set; } = string.Empty;
    public int Cupo { get; set; }
    public decimal PresupuestoDisponible { get; set; }
    public decimal MontoEstimado { get; set; }
    public int VigenciaListaDeEsperaDias { get; set; }
    public int AperturaDias { get; set; }
    public int CierreDias { get; set; }
    public int LimiteSubsanacionDias { get; set; }
    public List<DocumentoManifiesto> Documentos { get; set; } = new();
    public List<PostulacionConsolidadaManifiesto> Postulaciones { get; set; } = new();
}

public sealed class PostulacionConsolidadaManifiesto
{
    public string Clave { get; set; } = string.Empty;
    public int NumeroReservado { get; set; }
    public string CandidatoClave { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public decimal Nota { get; set; }
}

public sealed class EvaluacionManifiesto
{
    public string Evaluador1Nombre { get; set; } = string.Empty;
    public string Evaluador2Nombre { get; set; } = string.Empty;
    public decimal UmbralDiscrepancia { get; set; }
    public decimal PuntajeMinimoAprobacion { get; set; }
    public List<CriterioManifiesto> Rubrica { get; set; } = new();
    public List<EvaluacionCicloManifiesto> EvaluacionesCicloEnCurso { get; set; } = new();
}

public sealed class CriterioManifiesto
{
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal Peso { get; set; }
    public decimal Minimo { get; set; }
    public decimal Maximo { get; set; }
}

public sealed class EvaluacionCicloManifiesto
{
    public string PostulacionClave { get; set; } = string.Empty;
    public string Evaluador { get; set; } = string.Empty;
    public decimal? Nota { get; set; }
    public string? Comentario { get; set; }
    public string Estado { get; set; } = string.Empty;
}
