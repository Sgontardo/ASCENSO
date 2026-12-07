using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Domain.Consentimientos;

// Consentimiento de presentación al donante (HU-67; docs/ddd/area-6/09-agregado-consentimiento-de-presentacion.md).

/// <summary>
/// Lo único que un becario puede autorizar. Ingreso familiar, composición familiar e identificación no existen aquí:
/// es imposible autorizarlos (I-CO2, CA-67.4, RN-22).
/// </summary>
public enum DatoAutorizado
{
    Nombre,
    Universidad,
    Carrera,
    Promedio,
    Testimonio
}

public enum EstadoDeConsentimiento
{
    Otorgado,
    Retirado
}

/// <summary>Un otorgamiento o un retiro, con sus datos; el historial nunca se borra (I-CO6).</summary>
public sealed record CambioDeConsentimiento(
    EstadoDeConsentimiento Estado, IReadOnlyList<DatoAutorizado> Datos, string? Testimonio, DateTimeOffset Fecha);

public sealed class ConsentimientoDePresentacion : RaizDeAgregado
{
    public const int LargoMaximoDelTestimonio = 1000;

    /// <summary>Los datos que la plataforma nunca comparte, aunque el becario quiera.</summary>
    public static readonly IReadOnlyList<string> DatosQueNuncaSeComparten =
        new[] { "Ingreso familiar", "Composición familiar", "Identificación" };

    private static readonly HashSet<string> Prohibidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "IngresoFamiliar", "Ingreso", "ComposicionFamiliar", "Familia", "Identificacion", "Cedula", "CedulaDeIdentidad", "Documento"
    };

    private readonly List<CambioDeConsentimiento> _historial = new();

    private ConsentimientoDePresentacion() { }

    /// <summary>Uno por beca: su identidad es la de la beca.</summary>
    public Guid BecaId { get; private set; }
    public Guid BecarioId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public EstadoDeConsentimiento Estado { get; private set; }
    public IReadOnlyList<CambioDeConsentimiento> Historial => _historial.AsReadOnly();

    public CambioDeConsentimiento Vigente => _historial[^1];

    /// <summary>
    /// Solo el propio becario y con la beca vigente (I-CO3). Cambiar los datos de uno ya otorgado es otro otorgamiento.
    /// </summary>
    public static Result<ConsentimientoDePresentacion> Otorgar(ConsentimientoDePresentacion? actual, BecaDelConsentimiento beca,
        Guid becarioQueDecide, IEnumerable<string> datos, string? testimonio, DateTimeOffset ahora)
    {
        if (becarioQueDecide != beca.BecarioId) return ConsentimientoErrors.AccesoDenegado;
        if (!beca.Vigente) return ConsentimientoErrors.BecaNoVigente;
        var autorizados = Validar(datos, ref testimonio);
        if (autorizados.EsFallo) return autorizados.Error;

        var consentimiento = actual ?? new ConsentimientoDePresentacion
        {
            BecaId = beca.BecaId,
            BecarioId = beca.BecarioId,
            ProgramaId = beca.ProgramaId
        };
        consentimiento.Estado = EstadoDeConsentimiento.Otorgado;
        consentimiento._historial.Add(new CambioDeConsentimiento(EstadoDeConsentimiento.Otorgado, autorizados.Valor, testimonio, ahora));
        consentimiento.Registrar(new ConsentimientoOtorgado(consentimiento.BecaId, consentimiento.BecarioId, consentimiento.ProgramaId,
            autorizados.Valor.Select(d => d.ToString()).ToList(), testimonio is not null, ahora));
        return consentimiento;
    }

    /// <summary>Aplica a todo reporte generado después; los ya enviados no cambian (I-CO4).</summary>
    public Result Retirar(Guid becarioQueDecide, DateTimeOffset ahora)
    {
        if (becarioQueDecide != BecarioId) return ConsentimientoErrors.AccesoDenegado;
        if (Estado != EstadoDeConsentimiento.Otorgado) return ConsentimientoErrors.NoOtorgado;
        Estado = EstadoDeConsentimiento.Retirado;
        _historial.Add(new CambioDeConsentimiento(EstadoDeConsentimiento.Retirado, Array.Empty<DatoAutorizado>(), null, ahora));
        Registrar(new ConsentimientoRetirado(BecaId, BecarioId, ProgramaId, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Datos con los que el becario puede aparecer en un reporte con esa fecha de corte y ese periodo: el estado vigente
    /// a la fecha de corte debe ser Otorgado (CA-67.3), y si la beca terminó, solo en periodos que empezaron antes de
    /// su fin (FA-3). Sin consentimiento, nada (I-CO1).
    /// </summary>
    public IReadOnlyList<DatoAutorizado>? AplicaA(DateTimeOffset fechaDeCorte, DateOnly inicioDelPeriodo, DateOnly? finDeLaBeca) =>
        PresentacionA(fechaDeCorte, inicioDelPeriodo, finDeLaBeca)?.Datos;

    /// <summary>El otorgamiento que rige a la fecha de corte (con su testimonio), o nada si no aplica.</summary>
    public CambioDeConsentimiento? PresentacionA(DateTimeOffset fechaDeCorte, DateOnly inicioDelPeriodo, DateOnly? finDeLaBeca)
    {
        if (finDeLaBeca is { } fin && fin < inicioDelPeriodo) return null;
        var vigente = _historial.LastOrDefault(c => c.Fecha <= fechaDeCorte);
        return vigente is { Estado: EstadoDeConsentimiento.Otorgado } ? vigente : null;
    }

    private static Result<IReadOnlyList<DatoAutorizado>> Validar(IEnumerable<string> datos, ref string? testimonio)
    {
        var lista = new List<DatoAutorizado>();
        foreach (var texto in datos.Select(d => d?.Trim() ?? string.Empty))
        {
            if (Prohibidos.Contains(texto.Replace(" ", string.Empty))) return ConsentimientoErrors.DatoProhibido(texto);
            if (!Enum.TryParse<DatoAutorizado>(texto, ignoreCase: true, out var dato) || !Enum.IsDefined(dato))
                return ConsentimientoErrors.DatoDesconocido(texto);
            if (!lista.Contains(dato)) lista.Add(dato);
        }
        if (lista.Count == 0) return ConsentimientoErrors.SinDatos;

        testimonio = string.IsNullOrWhiteSpace(testimonio) ? null : testimonio.Trim();
        if (lista.Contains(DatoAutorizado.Testimonio) != testimonio is not null) return ConsentimientoErrors.TestimonioInconsistente;
        if (testimonio is { Length: > LargoMaximoDelTestimonio }) return ConsentimientoErrors.TestimonioLargo;
        return lista.OrderBy(d => d).ToList();
    }
}

/// <summary>Lo que el consentimiento necesita saber de la beca (proyectada de los eventos de Programas y del Área 5).</summary>
public sealed record BecaDelConsentimiento(Guid BecaId, Guid BecarioId, Guid ProgramaId, string Estado, DateOnly? FinalizadaEl)
{
    /// <summary>Otorgada, Activa o Suspendida; Revocada y Concluida ya no.</summary>
    public bool Vigente => Estado is not ("Revocada" or "Concluida");
}

public static class ConsentimientoErrors
{
    public static readonly Error AccesoDenegado =
        new("Consentimiento.AccesoDenegado", "Solo el becario de la beca puede decidir sobre su consentimiento.");
    public static readonly Error BecaNoVigente =
        new("Consentimiento.BecaNoVigente", "No tiene una beca vigente para otorgar el consentimiento.");
    public static readonly Error NoOtorgado =
        new("Consentimiento.NoOtorgado", "No hay un consentimiento otorgado que retirar.");
    public static readonly Error SinDatos =
        new("Validacion.ConsentimientoSinDatos", "Elija al menos un dato que autoriza compartir.");
    public static readonly Error TestimonioInconsistente = new("Validacion.TestimonioInconsistente",
        "Para autorizar el testimonio escríbalo; si no lo autoriza, no lo envíe.");
    public static readonly Error TestimonioLargo = new("Validacion.TestimonioDemasiadoLargo",
        $"El testimonio puede tener hasta {ConsentimientoDePresentacion.LargoMaximoDelTestimonio} caracteres.");
    public static readonly Error BecaNoEncontrada =
        new("Consentimiento.BecaNoEncontrado", "La beca no existe.");

    public static Error DatoProhibido(string dato) => new("Validacion.DatoNoAutorizable",
        $"\"{dato}\" nunca se comparte con los donantes: solo puede autorizar nombre, universidad, carrera, promedio y testimonio.");

    public static Error DatoDesconocido(string dato) => new("Validacion.DatoDesconocido",
        $"\"{dato}\" no es un dato que se pueda autorizar: elija entre nombre, universidad, carrera, promedio y testimonio.");
}

/// <summary>Va a la bitácora y a Comunicaciones, que confirma al becario (CA-67.2).</summary>
public sealed record ConsentimientoOtorgado(
    Guid BecaId, Guid BecarioId, Guid ProgramaId, IReadOnlyList<string> DatosAutorizados, bool ConTestimonio,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record ConsentimientoRetirado(Guid BecaId, Guid BecarioId, Guid ProgramaId, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);
