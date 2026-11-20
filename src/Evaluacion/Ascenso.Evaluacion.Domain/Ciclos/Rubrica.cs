using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>Estados de la rúbrica del ciclo, con los nombres del documento oficial (decisión 7 de 18).</summary>
public enum EstadoRubrica
{
    /// <summary>Aún no se guardó una versión válida.</summary>
    Borrador,

    /// <summary>Guardada y válida; puede modificarse hasta la primera asignación.</summary>
    Vigente,

    /// <summary>Desde la primera asignación del ciclo; ya no cambia (RD-06, RN-06b).</summary>
    Congelada
}

/// <summary>
/// Rúbrica de evaluación de un ciclo (RF-07). Entidad interna de <see cref="CicloDeEvaluacion"/>: solo el
/// agregado la cambia, después de validar la definición completa.
/// </summary>
public sealed class Rubrica
{
    private readonly List<Criterio> _criterios = new();

    private Rubrica() { } // EF Core

    internal static Rubrica EnBorrador() => new() { Estado = EstadoRubrica.Borrador };

    public EstadoRubrica Estado { get; private set; }
    public IReadOnlyList<Criterio> Criterios => _criterios.AsReadOnly();

    /// <summary>Null mientras la rúbrica está en Borrador.</summary>
    public UmbralDeDiscrepancia? Umbral { get; private set; }

    /// <summary>Opcional: null si el programa no usa puntaje mínimo de aprobación (RD-08).</summary>
    public PuntajeMinimoDeAprobacion? PuntajeMinimo { get; private set; }

    public bool EstaCongelada => Estado == EstadoRubrica.Congelada;

    /// <summary>La rúbrica ya tiene exactamente este contenido (RD-44).</summary>
    internal bool TieneElMismoContenido(
        IReadOnlyList<CriterioValidado> criterios, UmbralDeDiscrepancia umbral, PuntajeMinimoDeAprobacion? minimo) =>
        Equals(Umbral, umbral)
        && Equals(PuntajeMinimo, minimo)
        && _criterios.OrderBy(c => c.Orden)
            .Select(c => new CriterioValidado(c.Nombre, c.Descripcion, c.Peso, c.Rango))
            .SequenceEqual(criterios);

    /// <summary>Reemplaza el contenido por uno ya validado y deja la rúbrica Vigente.</summary>
    internal void Reemplazar(
        IReadOnlyList<CriterioValidado> criterios, UmbralDeDiscrepancia umbral, PuntajeMinimoDeAprobacion? minimo)
    {
        _criterios.Clear();
        _criterios.AddRange(criterios.Select((c, i) => new Criterio(CriterioId.Nuevo(), i + 1, c)));
        Umbral = umbral;
        PuntajeMinimo = minimo;
        Estado = EstadoRubrica.Vigente;
    }

    internal void Congelar() => Estado = EstadoRubrica.Congelada;

    /// <summary>
    /// Verifica las notas de una evaluación contra los criterios (HU-18): cada nota es de un criterio de la rúbrica
    /// (RD-64), toda puntuación ingresada está en su rango (FA-3, CA-18.3) y, si <paramref name="exigirCompletas"/>,
    /// todos los criterios tienen puntuación y comentario (FA-2). Las notas parciales valen para el borrador.
    /// </summary>
    public Result VerificarNotas(IReadOnlyCollection<NotaDeCriterio> notas, bool exigirCompletas)
    {
        var porId = _criterios.ToDictionary(c => c.Id);

        foreach (var nota in notas)
        {
            if (!porId.TryGetValue(nota.CriterioId, out var criterio))
                return EvaluacionErrors.CriterioDesconocido(nota.CriterioId);
            if (nota.Puntuacion is { } puntuacion && !criterio.Rango.Contiene(puntuacion))
                return EvaluacionErrors.PuntuacionFueraDeRango(criterio.Nombre, criterio.Rango.Minimo, criterio.Rango.Maximo);
        }

        if (!exigirCompletas)
            return Result.Exito();

        var completos = notas.Where(n => n.EstaCompleta).Select(n => n.CriterioId).ToHashSet();
        var incompletos = _criterios.OrderBy(c => c.Orden).Where(c => !completos.Contains(c.Id)).Select(c => c.Nombre).ToList();
        return incompletos.Count == 0 ? Result.Exito() : EvaluacionErrors.NotasIncompletas(incompletos);
    }

    /// <summary>
    /// Puntaje del evaluador con la fórmula de las convenciones del Área 2: Σ (nota − mín) / (máx − mín) · peso,
    /// sobre 100, redondeado solo al final (CA-18.1, decisión 13). Exige notas ya verificadas y completas.
    /// </summary>
    public Puntaje CalcularPuntaje(IReadOnlyCollection<NotaDeCriterio> notas)
    {
        var puntuaciones = notas.ToDictionary(n => n.CriterioId, n => n.Puntuacion
            ?? throw new InvalidOperationException("Se calculó el puntaje con una nota sin puntuación."));

        var total = _criterios.Sum(c =>
            (puntuaciones[c.Id] - c.Rango.Minimo) / (c.Rango.Maximo - c.Rango.Minimo) * c.Peso.Valor);

        return Puntaje.Crear(total).Valor;
    }
}

/// <summary>Aspecto que se puntúa, con su peso y su rango (RF-07).</summary>
public sealed class Criterio
{
    private Criterio() { } // EF Core

    internal Criterio(CriterioId id, int orden, CriterioValidado datos)
    {
        Id = id;
        Orden = orden;
        Nombre = datos.Nombre;
        Descripcion = datos.Descripcion;
        Peso = datos.Peso;
        Rango = datos.Rango;
    }

    public CriterioId Id { get; private set; }

    /// <summary>Posición del criterio en la rúbrica, desde 1.</summary>
    public int Orden { get; private set; }

    public string Nombre { get; private set; } = string.Empty;
    public string Descripcion { get; private set; } = string.Empty;
    public Peso Peso { get; private set; } = null!;
    public RangoDePuntuacion Rango { get; private set; } = null!;
}

/// <summary>Criterio cuyos datos ya pasaron todas las validaciones; comparable por valor (RD-44).</summary>
internal sealed record CriterioValidado(string Nombre, string Descripcion, Peso Peso, RangoDePuntuacion Rango);
