using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

public enum EstadoRanking
{
    Preliminar = 1,
    Emitido = 2
}

public enum UbicacionRespectoDelCorte
{
    DentroDelCorte = 1,
    ListaDeEspera = 2,
    BajoPuntajeMinimo = 3
}

public enum TipoDeCasoLimite
{
    Empate = 1,
    PresupuestoInsuficiente = 2
}

/// <summary>Marca de discrepancia en una posición del ranking (HU-20 paso 3, HU-21, HU-22).</summary>
public sealed record Discrepancia
{
    /// <summary>Forma de resolución que conserva la marca al recalcular (HU-21 FA-3, RD-87).</summary>
    public const string FormaDecisionJustificada = "DecisionJustificada";

    /// <summary>Forma de resolución del envío de la evaluación adicional (HU-22 CA-22.1, RD-92).</summary>
    public const string FormaEvaluacionAdicional = "EvaluacionAdicional";

    private Discrepancia() { } // EF Core

    public Discrepancia(decimal diferencia, bool resuelta = false, string? formaDeResolucion = null, string? justificacion = null)
    {
        Diferencia = decimal.Round(diferencia, 2, MidpointRounding.AwayFromZero);
        Resuelta = resuelta;
        FormaDeResolucion = formaDeResolucion;
        Justificacion = justificacion;
    }

    public decimal Diferencia { get; private set; }
    public bool Resuelta { get; private set; }
    public string? FormaDeResolucion { get; private set; }
    public string? Justificacion { get; private set; }

    /// <summary>Resuelta por decisión justificada del Coordinador: es la única forma que se conserva sin reevaluar (RD-87).</summary>
    public bool EsDecisionJustificada =>
        Resuelta && string.Equals(FormaDeResolucion, FormaDecisionJustificada, StringComparison.Ordinal);

    /// <summary>
    /// La misma discrepancia, ya resuelta con la forma y justificación indicadas, conservando la diferencia
    /// detectada (HU-22 CA-22.2, CA-22.3, RD-92).
    /// </summary>
    public Discrepancia Resolver(string forma, string? justificacion = null) =>
        new(Diferencia, resuelta: true, formaDeResolucion: forma, justificacion: justificacion);

    /// <summary>Diferencia máx − mín entre puntajes Enviados; null si solo hay una evaluación (HU-21 FA-2).</summary>
    public static decimal? Entre(IReadOnlyCollection<Puntaje> puntajes)
    {
        if (puntajes.Count < 2)
            return null;

        var max = puntajes.Max(p => p.Valor);
        var min = puntajes.Min(p => p.Valor);
        return decimal.Round(max - min, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>Rol de quien resuelve una discrepancia (HU-22). Esta HU autoriza solo al Coordinador.</summary>
public enum RolDecisor
{
    Coordinador = 1,
    JefaturaDelComite = 2
}

/// <summary>Quien decide sobre la discrepancia, tomado del JWT (HU-22).</summary>
public sealed record Decisor(UsuarioId UsuarioId, RolDecisor Rol)
{
    /// <summary>RD-93: solo el Coordinador responsable queda autorizado para resolver en HU-22.</summary>
    public bool EsCoordinador => Rol == RolDecisor.Coordinador;
}

/// <summary>
/// Conflictos del decisor con los postulantes, permanentes entre ciclos (Área 7, HU-22).
/// </summary>
public sealed record ConflictosDelDecisor
{
    private readonly IReadOnlySet<PostulanteId> _postulantes;

    public ConflictosDelDecisor() : this(new HashSet<PostulanteId>()) { }

    public ConflictosDelDecisor(params PostulanteId[] postulantes)
        : this((IReadOnlySet<PostulanteId>)postulantes.ToHashSet()) { }

    public ConflictosDelDecisor(IReadOnlySet<PostulanteId> postulantes) => _postulantes = postulantes;

    public IReadOnlySet<PostulanteId> Postulantes => _postulantes;

    public bool TieneConflictoCon(PostulanteId postulanteId) => _postulantes.Contains(postulanteId);
}

/// <summary>
/// Selección de una postulación involucrada en un caso límite con la justificación de la decisión final
/// (HU-23 RD-96 a RD-98). Solo se construye con una justificación válida.
/// </summary>
public sealed record SeleccionJustificada
{
    private SeleccionJustificada(PostulacionId postulacionId, Justificacion justificacion)
    {
        PostulacionId = postulacionId;
        Justificacion = justificacion;
    }

    public PostulacionId PostulacionId { get; }
    public Justificacion Justificacion { get; }

    /// <summary>
    /// Crea la selección validando el texto; vacío o solo espacios devuelve el mensaje exacto de FA-3
    /// («Es obligatorio justificar la decisión final»).
    /// </summary>
    public static Result<SeleccionJustificada> Crear(PostulacionId postulacionId, string? justificacion)
    {
        var texto = Justificacion.Crear(justificacion);
        return texto.EsFallo
            ? RankingErrors.JustificacionDeDecisionFinalRequerida
            : new SeleccionJustificada(postulacionId, texto.Valor);
    }
}

/// <summary>
/// Decisión final registrada sobre un caso límite: quién decidió, su rol, las seleccionadas y la justificación
/// de cada una, con la justificación general opcional (HU-23 CA-23.6, RD-96 a RD-98).
/// </summary>
public sealed record ResolucionDeCasoLimite
{
    private ResolucionDeCasoLimite() { } // EF Core

    public ResolucionDeCasoLimite(
        UsuarioId decisorId,
        RolDecisor rol,
        IReadOnlyList<PostulacionId> seleccionadas,
        IReadOnlyDictionary<PostulacionId, string> justificacionesPorPostulacion,
        string? justificacionGeneral,
        DateTimeOffset resueltoEn)
    {
        DecisorId = decisorId;
        Rol = rol;
        Seleccionadas = seleccionadas;
        JustificacionesPorPostulacion = justificacionesPorPostulacion;
        JustificacionGeneral = justificacionGeneral;
        ResueltoEn = resueltoEn;
    }

    public UsuarioId DecisorId { get; private set; }
    public RolDecisor Rol { get; private set; }
    public IReadOnlyList<PostulacionId> Seleccionadas { get; private set; } = Array.Empty<PostulacionId>();

    public IReadOnlyDictionary<PostulacionId, string> JustificacionesPorPostulacion { get; private set; } =
        new Dictionary<PostulacionId, string>();

    public string? JustificacionGeneral { get; private set; }
    public DateTimeOffset ResueltoEn { get; private set; }
}

/// <summary>Snapshot del cupo del ciclo y presupuesto disponible consultados al Área 3 al consolidar.</summary>
public sealed record CondicionesDeOtorgamiento
{
    private CondicionesDeOtorgamiento() { } // EF Core

    public CondicionesDeOtorgamiento(int cupoDelCiclo, Dinero presupuestoDisponible)
    {
        if (cupoDelCiclo < 0)
            throw new ArgumentOutOfRangeException(nameof(cupoDelCiclo), "El cupo del ciclo no puede ser negativo.");

        CupoDelCiclo = cupoDelCiclo;
        PresupuestoDisponible = presupuestoDisponible;
    }

    public int CupoDelCiclo { get; private set; }
    public Dinero PresupuestoDisponible { get; private set; } = Dinero.Cero;
}

/// <summary>Ubicación de la línea de corte (0 = nadie seleccionado) y recursos acumulados dentro del corte.</summary>
public sealed record LineaDeCorte
{
    private LineaDeCorte() { } // EF Core

    public LineaDeCorte(int ultimaPosicionDentro, int cupoUsado, Dinero presupuestoUsado)
    {
        UltimaPosicionDentro = ultimaPosicionDentro;
        CupoUsado = cupoUsado;
        PresupuestoUsado = presupuestoUsado;
    }

    public int UltimaPosicionDentro { get; private set; }
    public int CupoUsado { get; private set; }
    public Dinero PresupuestoUsado { get; private set; } = Dinero.Cero;

    public static LineaDeCorte SinSeleccionados() => new(0, 0, Dinero.Cero);
}

/// <summary>Fecha límite de vigencia de la lista de espera fijada al emitir el ranking (HU-20 paso 8, RD-85).</summary>
public sealed record VigenciaDeListaDeEspera
{
    private VigenciaDeListaDeEspera() { } // EF Core

    private VigenciaDeListaDeEspera(DateOnly hasta) => Hasta = hasta;

    public DateOnly Hasta { get; private set; }

    public static Result<VigenciaDeListaDeEspera> Crear(DateOnly hasta, DateOnly hoy) =>
        hasta > hoy ? new VigenciaDeListaDeEspera(hasta) : RankingErrors.VigenciaNoFutura;

    /// <summary>
    /// La lista deja de estar vigente al llegar la fecha <see cref="Hasta"/>: ese mismo día ya no se propone a nadie
    /// y el proceso programado la cierra (HU-24 FA-3, HU-25 CA-25.1, RD-105).
    /// </summary>
    public bool Vencio(DateOnly hoy) => hoy >= Hasta;
}

/// <summary>Entrada de una postulación En evaluación para el servicio de consolidación (solo puntajes Enviados).</summary>
public sealed record PostulacionAConsolidar(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    string NombreDelPostulante,
    DateTimeOffset RecibidaEn,
    Dinero MontoEstimado,
    IReadOnlyList<Puntaje> PuntajesEnviados,
    string Identificacion = "",
    Guid? UniversidadId = null,
    Guid? CarreraId = null);

/// <summary>Salida del servicio de consolidación por postulación, ya ordenada para la política de línea de corte.</summary>
public sealed record ResultadoDeConsolidacion(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    string NombreDelPostulante,
    DateTimeOffset RecibidaEn,
    Puntaje PuntajeConsolidado,
    Dinero MontoEstimado,
    Discrepancia? Discrepancia,
    IReadOnlyList<decimal> PuntajesOriginales,
    string Identificacion = "",
    Guid? UniversidadId = null,
    Guid? CarreraId = null);
