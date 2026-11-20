using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>
/// La evaluación de un ciclo de postulación (agregado core, HU-15, HU-16, HU-19). Comparte el identificador
/// del ciclo de postulación del Área 1. Protege juntas la rúbrica y el inicio de la evaluación, para que la
/// rúbrica no cambie una vez asignados los evaluadores (RN-06b, RD-06).
/// </summary>
public sealed class CicloDeEvaluacion : RaizDeAgregado
{
    /// <summary>Suma exacta que deben tener los pesos de la rúbrica (RN-06a).</summary>
    public const decimal SumaDePesos = 100m;

    /// <summary>Evaluaciones válidas que exige cada postulación sin excepción (RN-07).</summary>
    public const int MinimoDeEvaluaciones = 2;

    /// <summary>Evaluaciones válidas que exige una postulación con excepción de evaluador único (HU-16 FA-1).</summary>
    public const int MinimoConExcepcion = 1;

    private readonly List<ExcepcionDeEvaluadorUnico> _excepciones = new();

    private CicloDeEvaluacion() { } // EF Core

    private CicloDeEvaluacion(CicloId id, ProgramaId programaId, DateTimeOffset aperturaDelCiclo)
    {
        Id = id;
        ProgramaId = programaId;
        AperturaDelCiclo = aperturaDelCiclo;
        Rubrica = Rubrica.EnBorrador();
        Periodo = PeriodoDeRevision.NoIniciado();
    }

    public CicloId Id { get; private set; }
    public ProgramaId ProgramaId { get; private set; }

    /// <summary>Fecha de apertura del ciclo de postulación; ordena los ciclos del programa (RD-45).</summary>
    public DateTimeOffset AperturaDelCiclo { get; private set; }

    public Rubrica Rubrica { get; private set; } = null!;

    /// <summary>Periodo de revisión: NoIniciado hasta la primera asignación, que lo abre con su fecha límite.</summary>
    public PeriodoDeRevision Periodo { get; private set; } = PeriodoDeRevision.NoIniciado();

    /// <summary>Excepciones de evaluador único autorizadas en el ciclo, una por postulación (RD-53).</summary>
    public IReadOnlyList<ExcepcionDeEvaluadorUnico> Excepciones => _excepciones.AsReadOnly();

    /// <summary>Todavía no hubo asignaciones: la próxima debe fijar la fecha límite (RD-47).</summary>
    public bool EsPrimeraAsignacion => Periodo.Estado == EstadoPeriodo.NoIniciado;

    public bool RevisionAbierta => Periodo.EstaAbierto;

    /// <summary>Fábrica: el ciclo nace con la rúbrica en Borrador y sin criterios.</summary>
    public static CicloDeEvaluacion Abrir(CicloId id, ProgramaId programaId, DateTimeOffset aperturaDelCiclo) =>
        new(id, programaId, aperturaDelCiclo);

    /// <summary>
    /// Valida la definición completa y, solo si es válida, la guarda (HU-15 pasos 5 a 7, FA-1 a FA-4):
    /// Borrador → Vigente con <see cref="RubricaGuardada"/>; Vigente con cambios → <see cref="RubricaModificada"/>;
    /// Vigente sin cambios → nada (RD-44). Si falla, la rúbrica no cambia (RD-40).
    /// </summary>
    public Result GuardarRubrica(DefinicionDeRubrica definicion, DateTimeOffset ahora)
    {
        if (Rubrica.EstaCongelada)
            return RubricaErrors.Congelada;

        var criterios = ValidarCriterios(definicion.Criterios ?? Array.Empty<DefinicionDeCriterio>());
        if (criterios.EsFallo)
            return criterios.Error;

        var suma = criterios.Valor.Sum(c => c.Peso.Valor);
        if (suma != SumaDePesos)
            return RubricaErrors.PesosNoSumanCien(suma);

        var umbral = UmbralDeDiscrepancia.Crear(definicion.UmbralDeDiscrepancia);
        if (umbral.EsFallo)
            return umbral.Error;

        PuntajeMinimoDeAprobacion? minimo = null;
        if (definicion.PuntajeMinimoDeAprobacion is { } valorMinimo)
        {
            var resultado = PuntajeMinimoDeAprobacion.Crear(valorMinimo);
            if (resultado.EsFallo)
                return resultado.Error;
            minimo = resultado.Valor;
        }

        var eraBorrador = Rubrica.Estado == EstadoRubrica.Borrador;
        if (!eraBorrador && Rubrica.TieneElMismoContenido(criterios.Valor, umbral.Valor, minimo))
            return Result.Exito();

        Rubrica.Reemplazar(criterios.Valor, umbral.Valor, minimo);

        var registrados = CriteriosRegistrados();
        Registrar(eraBorrador
            ? new RubricaGuardada(Id, ProgramaId, registrados, umbral.Valor.Puntos, minimo?.Valor, ahora)
            : new RubricaModificada(Id, ProgramaId, registrados, umbral.Valor.Puntos, minimo?.Valor, ahora));

        return Result.Exito();
    }

    /// <summary>
    /// Registra una asignación de evaluadores del ciclo (HU-16), según el periodo de revisión:
    /// <list type="bullet">
    /// <item>rúbrica en Borrador → <see cref="CicloErrors.RubricaNoVigente"/> (RD-41, FA-5);</item>
    /// <item>periodo Cerrado → <see cref="CicloErrors.PeriodoDeRevisionCerrado"/> (RD-55);</item>
    /// <item>primera asignación: exige la fecha límite (RD-47), abre el periodo y congela la rúbrica con
    /// <see cref="RubricaCongelada"/> (RD-06);</item>
    /// <item>siguientes: éxito sin cambios; la fecha límite no cambia aunque se envíe otra.</item>
    /// </list>
    /// </summary>
    public Result RegistrarAsignacion(FechaLimite? fechaLimiteSiEsPrimera, DateTimeOffset ahora)
    {
        if (Rubrica.Estado == EstadoRubrica.Borrador)
            return CicloErrors.RubricaNoVigente;

        switch (Periodo.Estado)
        {
            case EstadoPeriodo.Cerrado:
                return CicloErrors.PeriodoDeRevisionCerrado;
            case EstadoPeriodo.Abierto:
                return Result.Exito();
        }

        if (fechaLimiteSiEsPrimera is null)
            return CicloErrors.FechaLimiteRequerida;

        Periodo = Periodo.Abrir(fechaLimiteSiEsPrimera);
        if (!Rubrica.EstaCongelada)
        {
            Rubrica.Congelar();
            Registrar(new RubricaCongelada(Id, ProgramaId, ahora));
        }

        return Result.Exito();
    }

    /// <summary>
    /// Autoriza que la postulación tenga una sola evaluación válida (HU-16 FA-1) y registra
    /// <see cref="ExcepcionDeEvaluadorUnicoAutorizada"/>. Si ya estaba autorizada, no hace nada (RD-53).
    /// </summary>
    public Result AutorizarEvaluadorUnico(
        PostulacionId postulacionId, Justificacion justificacion, UsuarioId coordinadorId, DateTimeOffset ahora)
    {
        if (TieneExcepcion(postulacionId))
            return Result.Exito();

        _excepciones.Add(new ExcepcionDeEvaluadorUnico(postulacionId, justificacion, coordinadorId, ahora));
        Registrar(new ExcepcionDeEvaluadorUnicoAutorizada(
            Id, ProgramaId, postulacionId, justificacion.Texto, coordinadorId, ahora));
        return Result.Exito();
    }

    /// <summary>Evaluaciones válidas que debe tener la postulación: 2, o 1 con excepción (RN-07, RD-53).</summary>
    public int MinimoDeEvaluacionesPara(PostulacionId postulacionId) =>
        TieneExcepcion(postulacionId) ? MinimoConExcepcion : MinimoDeEvaluaciones;

    /// <summary>
    /// Cierra el periodo de revisión. Interno: solo para pruebas hasta que la HU-19 agregue
    /// <c>CerrarPeriodoDeRevision</c> con sus reglas.
    /// </summary>
    internal void CerrarPeriodo(DateTimeOffset ahora) => Periodo = Periodo.Cerrar(ahora);

    private bool TieneExcepcion(PostulacionId postulacionId) =>
        _excepciones.Any(e => e.PostulacionId == postulacionId);

    /// <summary>Por criterio, en orden: completo, no repetido (RD-42), peso y rango válidos (FA-2, RD-43).</summary>
    private static Result<IReadOnlyList<CriterioValidado>> ValidarCriterios(IReadOnlyList<DefinicionDeCriterio> definiciones)
    {
        var validados = new List<CriterioValidado>(definiciones.Count);
        var nombres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < definiciones.Count; i++)
        {
            var definicion = definiciones[i];
            var nombre = definicion.Nombre?.Trim() ?? string.Empty;
            var descripcion = definicion.Descripcion?.Trim() ?? string.Empty;

            if (nombre.Length == 0 || descripcion.Length == 0)
                return RubricaErrors.CriterioIncompleto(i + 1);

            if (!nombres.Add(nombre))
                return RubricaErrors.CriterioRepetido(nombre);

            var peso = Peso.Crear(definicion.Peso);
            if (peso.EsFallo)
                return RubricaErrors.EnCriterio(nombre, peso.Error);

            var rango = RangoDePuntuacion.Crear(definicion.Minimo, definicion.Maximo);
            if (rango.EsFallo)
                return RubricaErrors.EnCriterio(nombre, rango.Error);

            validados.Add(new CriterioValidado(nombre, descripcion, peso.Valor, rango.Valor));
        }

        return validados;
    }

    private IReadOnlyList<CriterioRegistrado> CriteriosRegistrados() =>
        Rubrica.Criterios
            .OrderBy(c => c.Orden)
            .Select(c => new CriterioRegistrado(c.Id, c.Nombre, c.Descripcion, c.Peso.Valor, c.Rango.Minimo, c.Rango.Maximo))
            .ToList();
}
