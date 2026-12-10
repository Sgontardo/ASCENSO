using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Domain.Rankings;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>Posición de una postulación dentro del ranking del ciclo (entidad interna de <see cref="Ranking"/>).</summary>
public sealed class PosicionEnRanking
{
    private PosicionEnRanking() { } // EF Core

    private PosicionEnRanking(
        int posicion,
        PostulacionId postulacionId,
        PostulanteId postulanteId,
        string nombreDelPostulante,
        DateTimeOffset recibidaEn,
        Puntaje puntajeConsolidado,
        Dinero montoEstimado,
        Discrepancia? discrepancia,
        UbicacionRespectoDelCorte ubicacion,
        string identificacion = "",
        Guid? universidadId = null,
        Guid? carreraId = null)
    {
        Posicion = posicion;
        PostulacionId = postulacionId;
        PostulanteId = postulanteId;
        NombreDelPostulante = nombreDelPostulante;
        RecibidaEn = recibidaEn;
        PuntajeConsolidado = puntajeConsolidado;
        MontoEstimado = montoEstimado;
        Discrepancia = discrepancia;
        Ubicacion = ubicacion;
        Identificacion = identificacion;
        UniversidadId = universidadId;
        CarreraId = carreraId;
    }

    public int Posicion { get; private set; }
    public PostulacionId PostulacionId { get; private set; }
    public PostulanteId PostulanteId { get; private set; }
    public string NombreDelPostulante { get; private set; } = string.Empty;
    public DateTimeOffset RecibidaEn { get; private set; }
    public Puntaje PuntajeConsolidado { get; private set; } = null!;
    public Dinero MontoEstimado { get; private set; } = Dinero.Cero;
    public Discrepancia? Discrepancia { get; private set; }
    public UbicacionRespectoDelCorte Ubicacion { get; private set; }

    /// <summary>Identificación del postulante para el otorgamiento (aditivo, HU-20, RF-09).</summary>
    public string Identificacion { get; private set; } = string.Empty;

    /// <summary>Universidad de destino del otorgamiento (aditivo, HU-20, RF-09); null si Área 1 no la informa.</summary>
    public Guid? UniversidadId { get; private set; }

    /// <summary>Carrera de destino del otorgamiento (aditivo, HU-20, RF-09); null si Área 1 no la informa.</summary>
    public Guid? CarreraId { get; private set; }

    public bool TieneDiscrepanciaSinResolver => Discrepancia is { Resuelta: false };

    /// <summary>
    /// Reemplaza la marca conservando la diferencia detectada y fijando la resolución (HU-22 CA-22.2, RD-92).
    /// No toca el puntaje consolidado ni las evaluaciones; sin marca previa no crea una artificial.
    /// </summary>
    internal void Resolver(string forma, string? justificacion = null)
    {
        if (Discrepancia is { } actual)
            Discrepancia = actual.Resolver(forma, justificacion);
    }

    internal static PosicionEnRanking Crear(int posicion, ResultadoDeConsolidacion r, UbicacionRespectoDelCorte ubicacion) =>
        new(posicion, r.PostulacionId, r.PostulanteId, r.NombreDelPostulante, r.RecibidaEn,
            r.PuntajeConsolidado, r.MontoEstimado, r.Discrepancia, ubicacion,
            r.Identificacion, r.UniversidadId, r.CarreraId);

    /// <summary>Ubica la posición en el nuevo orden al resolver un caso límite (HU-23 RD-98).</summary>
    internal void Reubicar(int posicion, UbicacionRespectoDelCorte ubicacion)
    {
        Posicion = posicion;
        Ubicacion = ubicacion;
    }
}

/// <summary>Caso límite detectado en la línea de corte (entidad interna de <see cref="Ranking"/>, HU-20 FA-3/FA-4, HU-23).</summary>
public sealed class CasoLimite
{
    private CasoLimite() { } // EF Core

    private CasoLimite(
        CasoLimiteId id,
        TipoDeCasoLimite tipo,
        IReadOnlyList<PostulacionId> postulacionesInvolucradas,
        int? cuposEnDisputa,
        Dinero? presupuestoRestante)
    {
        Id = id;
        Tipo = tipo;
        PostulacionesInvolucradas = postulacionesInvolucradas;
        CuposEnDisputa = cuposEnDisputa;
        PresupuestoRestante = presupuestoRestante;
        Resuelto = false;
    }

    public CasoLimiteId Id { get; private set; }
    public TipoDeCasoLimite Tipo { get; private set; }
    public IReadOnlyList<PostulacionId> PostulacionesInvolucradas { get; private set; } = Array.Empty<PostulacionId>();
    public int? CuposEnDisputa { get; private set; }
    public Dinero? PresupuestoRestante { get; private set; }
    public bool Resuelto { get; private set; }

    /// <summary>Decisión final registrada al resolverse; null mientras siga pendiente (HU-23 CA-23.6).</summary>
    public ResolucionDeCasoLimite? Resolucion { get; private set; }

    /// <summary>Solo Empate sin resolver bloquea la emisión; PresupuestoInsuficiente es informativo/opcional (RD-84).</summary>
    public bool BloqueaEmision => Tipo == TipoDeCasoLimite.Empate && !Resuelto;

    /// <summary>Marca el caso como resuelto conservando la decisión final (HU-23 RD-96 a RD-98).</summary>
    internal void MarcarResuelto(ResolucionDeCasoLimite resolucion)
    {
        Resolucion = resolucion;
        Resuelto = true;
    }

    public static CasoLimite Empate(IReadOnlyList<PostulacionId> involucradas, int cuposEnDisputa, Dinero presupuestoRestante) =>
        new(CasoLimiteId.Nuevo(), TipoDeCasoLimite.Empate, involucradas, cuposEnDisputa, presupuestoRestante);

    public static CasoLimite PresupuestoInsuficiente(IReadOnlyList<PostulacionId> involucradas, Dinero presupuestoRestante) =>
        new(CasoLimiteId.Nuevo(), TipoDeCasoLimite.PresupuestoInsuficiente, involucradas, null, presupuestoRestante);
}

/// <summary>
/// Ranking de postulaciones del ciclo (agregado core, identidad 1:1 con <see cref="CicloId"/>; HU-20 a HU-23).
/// Máquina de estados: <see cref="EstadoRanking.Preliminar"/> → <see cref="EstadoRanking.Emitido"/> (definitivo).
/// </summary>
public sealed class Ranking : RaizDeAgregado
{
    private readonly List<PosicionEnRanking> _posiciones = new();
    private readonly List<CasoLimite> _casosLimite = new();
    private readonly EvaluacionAdicionalVigente _adicionalVigente = new();

    private Ranking() { } // EF Core

    private Ranking(CicloId cicloId, ProgramaId programaId, decimal? puntajeMinimoAplicado)
    {
        CicloId = cicloId;
        ProgramaId = programaId;
        Estado = EstadoRanking.Preliminar;
        PuntajeMinimoAplicado = puntajeMinimoAplicado;
    }

    public CicloId CicloId { get; private set; }
    public ProgramaId ProgramaId { get; private set; }
    public EstadoRanking Estado { get; private set; }
    public CondicionesDeOtorgamiento Condiciones { get; private set; } = new(0, Dinero.Cero);
    public LineaDeCorte LineaDeCorte { get; private set; } = LineaDeCorte.SinSeleccionados();
    public decimal? PuntajeMinimoAplicado { get; private set; }
    public string? Alerta { get; private set; }
    public VigenciaDeListaDeEspera? VigenciaListaDeEspera { get; private set; }
    public DateTimeOffset ConsolidadoEn { get; private set; }
    public DateTimeOffset? EmitidoEn { get; private set; }

    /// <summary>Periodo académico del ciclo, recibido del Área 1 al emitir (aditivo, HU-20, RF-09).</summary>
    public Guid? PeriodoAcademicoId { get; private set; }

    public IReadOnlyList<PosicionEnRanking> Posiciones => _posiciones.AsReadOnly();
    public IReadOnlyList<CasoLimite> CasosLimite => _casosLimite.AsReadOnly();

    /// <summary>
    /// Detalle de las seleccionadas con los metadatos que exige el otorgamiento del Área 3 (HU-20, RF-09). Es una
    /// proyección aditiva de solo lectura: <see cref="RankingEmitido.Seleccionadas"/> sigue siendo la lista de UUIDs.
    /// </summary>
    public IReadOnlyList<SeleccionadaParaOtorgamiento> DetalleSeleccionadas =>
        Seleccionadas.Select(p => new SeleccionadaParaOtorgamiento(
            p.PostulacionId,
            p.PostulanteId,
            p.NombreDelPostulante,
            p.Identificacion,
            p.UniversidadId,
            p.CarreraId,
            PeriodoAcademicoId,
            p.Discrepancia is not null)).ToList();

    public IReadOnlyList<PosicionEnRanking> Seleccionadas =>
        _posiciones.Where(p => p.Ubicacion == UbicacionRespectoDelCorte.DentroDelCorte).ToList();

    public IReadOnlyList<PosicionEnRanking> ParaListaDeEspera =>
        _posiciones.Where(p => p.Ubicacion == UbicacionRespectoDelCorte.ListaDeEspera).ToList();

    public IReadOnlyList<PosicionEnRanking> BajoPuntajeMinimo =>
        _posiciones.Where(p => p.Ubicacion == UbicacionRespectoDelCorte.BajoPuntajeMinimo).ToList();

    /// <summary>Especificación de emisión: Preliminar, sin discrepancias sin resolver ni empates en el corte (CA-20.5, FA-3, RD-84).</summary>
    public bool PuedeEmitirse =>
        Estado == EstadoRanking.Preliminar
        && !_posiciones.Any(p => p.TieneDiscrepanciaSinResolver)
        && !_casosLimite.Any(c => c.BloqueaEmision);

    /// <summary>Fábrica: consolida las evaluaciones y crea el ranking Preliminar del ciclo (HU-20 pasos 1 a 7).</summary>
    public static Result<Ranking> Consolidar(
        CicloDeEvaluacion ciclo,
        IReadOnlyList<PostulacionAConsolidar> postulaciones,
        CondicionesDeOtorgamiento condiciones,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        DateTimeOffset ahora)
    {
        if (!ciclo.Periodo.EstaCerrado)
            return RankingErrors.RevisionNoCerrada;

        var ranking = new Ranking(ciclo.Id, ciclo.ProgramaId, ciclo.Rubrica.PuntajeMinimo?.Valor);
        var aplicado = ranking.AplicarConsolidacion(
            ciclo, postulaciones, condiciones, servicioDeConsolidacion, politicaDeLineaDeCorte, ahora);
        if (aplicado.EsFallo)
            return aplicado.Error;

        return ranking;
    }

    /// <summary>Recalcula un ranking Preliminar conservando discrepancias ya resueltas por decisión (HU-20 FA-6, CA-20.7, RD-85).</summary>
    public Result Recalcular(
        CicloDeEvaluacion ciclo,
        IReadOnlyList<PostulacionAConsolidar> postulaciones,
        CondicionesDeOtorgamiento condiciones,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        DateTimeOffset ahora)
    {
        if (Estado == EstadoRanking.Emitido)
            return RankingErrors.YaEmitido;

        if (!ciclo.Periodo.EstaCerrado)
            return RankingErrors.RevisionNoCerrada;

        return AplicarConsolidacion(
            ciclo, postulaciones, condiciones, servicioDeConsolidacion, politicaDeLineaDeCorte, ahora);
    }

    /// <summary>
    /// Guardia común de las dos vías de resolución (HU-22 RD-93): ranking Preliminar; posición con discrepancia sin
    /// resolver; sin otra adicional vigente entre las evaluaciones cargadas; decisor autorizado (Coordinador) y sin
    /// conflicto con el postulante de esa posición. Application solo carga y pasa los agregados.
    /// </summary>
    public Result AsegurarResolucionPendiente(
        PostulacionId postulacionId,
        IReadOnlyList<Evaluacion> evaluacionesDeLaPostulacion,
        Decisor decisor,
        ConflictosDelDecisor conflictos,
        DateTimeOffset ahora)
    {
        if (Estado == EstadoRanking.Emitido)
            return RankingErrors.YaEmitido;

        if (!decisor.EsCoordinador)
            return Error.AccesoDenegado;

        var posicion = _posiciones.SingleOrDefault(p => p.PostulacionId == postulacionId);
        if (posicion is null || !posicion.TieneDiscrepanciaSinResolver)
            return RankingErrors.SinDiscrepanciaPendiente;

        if (_adicionalVigente.SeCumpleEn(evaluacionesDeLaPostulacion, ahora))
            return RankingErrors.EvaluacionAdicionalVigente;

        if (conflictos.TieneConflictoCon(posicion.PostulanteId))
            return Error.AccesoDenegado;

        return Result.Exito();
    }

    /// <summary>
    /// Resuelve la discrepancia con una decisión justificada del Coordinador (HU-22 FA-1, CA-22.2, CA-22.3): quita la
    /// marca sin cambiar el consolidado ni las evaluaciones y registra <see cref="DiscrepanciaResuelta"/>. Una
    /// justificación vacía no muta ni registra; no se emite <see cref="RankingConsolidado"/> porque no cambia el
    /// consolidado.
    /// </summary>
    public Result ResolverDiscrepanciaPorDecision(
        PostulacionId postulacionId,
        string? justificacion,
        IReadOnlyList<Evaluacion> evaluacionesDeLaPostulacion,
        Decisor decisor,
        ConflictosDelDecisor conflictos,
        DateTimeOffset ahora)
    {
        var puede = AsegurarResolucionPendiente(postulacionId, evaluacionesDeLaPostulacion, decisor, conflictos, ahora);
        if (puede.EsFallo)
            return puede;

        var texto = Justificacion.Crear(justificacion);
        if (texto.EsFallo)
            return RankingErrors.JustificacionDeDiscrepanciaRequerida;

        _posiciones.Single(p => p.PostulacionId == postulacionId)
            .Resolver(Discrepancia.FormaDecisionJustificada, texto.Valor.Texto);

        Registrar(new DiscrepanciaResuelta(
            CicloId, ProgramaId, postulacionId, Discrepancia.FormaDecisionJustificada,
            texto.Valor.Texto, null, decisor.UsuarioId, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Recalcula el ranking con la evaluación adicional ya Enviada y resuelve la discrepancia en la misma operación
    /// (HU-22 CA-22.1, RD-92, RD-95): exige Preliminar, revisión Cerrada y posición pendiente; consolida como HU-20;
    /// marca la posición resuelta con <see cref="Discrepancia.FormaEvaluacionAdicional"/>, sin crear una marca
    /// artificial si el nuevo rango ya no supera el umbral; registra <see cref="DiscrepanciaResuelta"/> con el id de
    /// la adicional y emite las alertas de consolidación solo para las discrepancias que siguen pendientes al final.
    /// </summary>
    public Result RecalcularYResolverPorEvaluacionAdicional(
        CicloDeEvaluacion ciclo,
        PostulacionId postulacionId,
        EvaluacionId evaluacionAdicionalId,
        UsuarioId evaluadorId,
        IReadOnlyList<PostulacionAConsolidar> postulaciones,
        CondicionesDeOtorgamiento condiciones,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        DateTimeOffset ahora)
    {
        if (Estado == EstadoRanking.Emitido)
            return RankingErrors.YaEmitido;

        if (!ciclo.Periodo.EstaCerrado)
            return RankingErrors.RevisionNoCerrada;

        var previa = _posiciones.SingleOrDefault(p => p.PostulacionId == postulacionId);
        if (previa is null || !previa.TieneDiscrepanciaSinResolver)
            return RankingErrors.SinDiscrepanciaPendiente;

        var calculado = CalcularYReemplazar(
            ciclo, postulaciones, condiciones, servicioDeConsolidacion, politicaDeLineaDeCorte, ahora);
        if (calculado.EsFallo)
            return calculado.Error;

        _posiciones.Single(p => p.PostulacionId == postulacionId)
            .Resolver(Discrepancia.FormaEvaluacionAdicional);

        Registrar(new DiscrepanciaResuelta(
            CicloId, ProgramaId, postulacionId, Discrepancia.FormaEvaluacionAdicional,
            null, evaluacionAdicionalId, evaluadorId, ahora));

        RegistrarEventosDeConsolidacion(calculado.Valor, ciclo.Rubrica, ahora);
        return Result.Exito();
    }

    /// <summary>
    /// Resuelve un caso límite del ranking Preliminar (HU-23 CA-23.1 a CA-23.6, FA-1 a FA-5, RD-96 a RD-100):
    /// exige caso pendiente, decisor sin conflicto con ningún involucrado, justificación por cada seleccionada,
    /// selección exacta de <c>N</c> en un empate o posteriores que quepan en presupuesto insuficiente; reubica las
    /// posiciones, renumera, recalcula la línea de corte y registra <see cref="CasoLimiteResuelto"/> (sin notificaciones).
    /// </summary>
    public Result ResolverCasoLimite(
        CasoLimiteId casoId,
        IReadOnlyList<SeleccionJustificada> seleccionadas,
        IReadOnlyList<PostulacionId> ordenParaListaDeEspera,
        string? justificacionGeneral,
        Decisor decisor,
        ConflictosDelDecisor conflictos,
        DateTimeOffset ahora)
    {
        if (Estado == EstadoRanking.Emitido)
            return RankingErrors.YaEmitido;

        if (decisor.Rol is not (RolDecisor.Coordinador or RolDecisor.JefaturaDelComite))
            return Error.AccesoDenegado;

        var caso = _casosLimite.SingleOrDefault(c => c.Id == casoId);
        if (caso is null)
            return RankingErrors.CasoLimiteNoEncontrado;
        if (caso.Resuelto)
            return RankingErrors.CasoLimiteYaResuelto;

        var idsSeleccionados = seleccionadas.Select(s => s.PostulacionId).ToList();
        if (idsSeleccionados.Distinct().Count() != idsSeleccionados.Count)
            return RankingErrors.SeleccionDeCasoLimiteInvalida;

        // RD-100: el decisor no puede tener conflicto con ningún involucrado ni con lo que selecciona.
        foreach (var id in caso.PostulacionesInvolucradas.Concat(idsSeleccionados).Distinct())
        {
            var posicion = _posiciones.SingleOrDefault(p => p.PostulacionId == id);
            if (posicion is not null && conflictos.TieneConflictoCon(posicion.PostulanteId))
                return Error.AccesoDenegado;
        }

        var cupoRestante = Math.Max(0, Condiciones.CupoDelCiclo - LineaDeCorte.CupoUsado);
        var presupuestoRestante = caso.PresupuestoRestante ?? Dinero.Cero;
        var general = string.IsNullOrWhiteSpace(justificacionGeneral) ? null : justificacionGeneral.Trim();

        IReadOnlyList<PostulacionId> bloqueInicialDeEspera;

        if (caso.Tipo == TipoDeCasoLimite.Empate)
        {
            if (seleccionadas.Count != (caso.CuposEnDisputa ?? 0))
                return RankingErrors.CantidadDeSeleccionadasInvalida;

            if (idsSeleccionados.Any(id => !caso.PostulacionesInvolucradas.Contains(id)))
                return RankingErrors.SeleccionDeCasoLimiteInvalida;

            if (seleccionadas.Count > cupoRestante)
                return RankingErrors.CupoInsuficienteParaSeleccion;

            var montoSeleccionado = Dinero.Sumar(_posiciones
                .Where(p => idsSeleccionados.Contains(p.PostulacionId))
                .Select(p => p.MontoEstimado));
            if (!montoSeleccionado.CabeEn(presupuestoRestante))
                return RankingErrors.PresupuestoInsuficienteParaSeleccion(presupuestoRestante.Valor);

            var noSeleccionadas = _posiciones
                .Where(p => caso.PostulacionesInvolucradas.Contains(p.PostulacionId)
                            && !idsSeleccionados.Contains(p.PostulacionId))
                .OrderBy(p => p.Posicion)
                .Select(p => p.PostulacionId)
                .ToList();

            if (ordenParaListaDeEspera.Count == 0)
            {
                bloqueInicialDeEspera = noSeleccionadas;
            }
            else
            {
                if (!EsPermutacion(ordenParaListaDeEspera, noSeleccionadas))
                    return RankingErrors.OrdenDeListaDeEsperaInvalido;

                bloqueInicialDeEspera = ordenParaListaDeEspera.ToList();
            }
        }
        else
        {
            // RD-97: dejar el cupo sin asignar (justificación general) o elegir posteriores de la lista de espera.
            if (seleccionadas.Count == 0)
            {
                if (general is null)
                    return RankingErrors.JustificacionDeDecisionFinalRequerida;
            }
            else
            {
                if (seleccionadas.Count > cupoRestante)
                    return RankingErrors.CupoInsuficienteParaSeleccion;

                foreach (var id in idsSeleccionados)
                {
                    if (caso.PostulacionesInvolucradas.Contains(id))
                        return RankingErrors.SeleccionDeCasoLimiteInvalida;

                    var posicion = _posiciones.SingleOrDefault(p => p.PostulacionId == id);
                    if (posicion is null || posicion.Ubicacion != UbicacionRespectoDelCorte.ListaDeEspera)
                        return RankingErrors.SeleccionDeCasoLimiteInvalida;
                }

                var montoSeleccionado = Dinero.Sumar(_posiciones
                    .Where(p => idsSeleccionados.Contains(p.PostulacionId))
                    .Select(p => p.MontoEstimado));
                if (!montoSeleccionado.CabeEn(presupuestoRestante))
                    return RankingErrors.PresupuestoInsuficienteParaSeleccion(presupuestoRestante.Valor);
            }

            bloqueInicialDeEspera = _posiciones
                .Where(p => caso.PostulacionesInvolucradas.Contains(p.PostulacionId))
                .OrderBy(p => p.Posicion)
                .Select(p => p.PostulacionId)
                .ToList();
        }

        ReubicarYResolver(caso, seleccionadas, bloqueInicialDeEspera, general, decisor, ahora);
        return Result.Exito();
    }

    /// <summary>RD-98: reubica, renumera, recalcula la línea de corte, marca el caso y registra el evento.</summary>
    private void ReubicarYResolver(
        CasoLimite caso,
        IReadOnlyList<SeleccionJustificada> seleccionadas,
        IReadOnlyList<PostulacionId> bloqueInicialDeEspera,
        string? justificacionGeneral,
        Decisor decisor,
        DateTimeOffset ahora)
    {
        var idsSeleccionados = seleccionadas.Select(s => s.PostulacionId).ToHashSet();
        var bloque = bloqueInicialDeEspera.ToHashSet();
        var ubicacionPrevia = _posiciones.ToDictionary(p => p.PostulacionId, p => p.Ubicacion);

        var dentro = _posiciones
            .Where(p => idsSeleccionados.Contains(p.PostulacionId)
                        || ubicacionPrevia[p.PostulacionId] == UbicacionRespectoDelCorte.DentroDelCorte)
            .OrderBy(p => p.Posicion)
            .ToList();

        var bloqueEnEspera = bloqueInicialDeEspera
            .Select(id => _posiciones.Single(p => p.PostulacionId == id))
            .ToList();

        var restoEnEspera = _posiciones
            .Where(p => ubicacionPrevia[p.PostulacionId] == UbicacionRespectoDelCorte.ListaDeEspera
                        && !bloque.Contains(p.PostulacionId)
                        && !idsSeleccionados.Contains(p.PostulacionId))
            .OrderBy(p => p.Posicion)
            .ToList();

        var bajoMinimo = _posiciones
            .Where(p => ubicacionPrevia[p.PostulacionId] == UbicacionRespectoDelCorte.BajoPuntajeMinimo)
            .OrderBy(p => p.Posicion)
            .ToList();

        var dentroIds = dentro.Select(p => p.PostulacionId).ToHashSet();
        var bajoIds = bajoMinimo.Select(p => p.PostulacionId).ToHashSet();
        var ordenFinal = dentro.Concat(bloqueEnEspera).Concat(restoEnEspera).Concat(bajoMinimo).ToList();

        for (var i = 0; i < ordenFinal.Count; i++)
        {
            var posicion = ordenFinal[i];
            var ubicacion = dentroIds.Contains(posicion.PostulacionId)
                ? UbicacionRespectoDelCorte.DentroDelCorte
                : bajoIds.Contains(posicion.PostulacionId)
                    ? UbicacionRespectoDelCorte.BajoPuntajeMinimo
                    : UbicacionRespectoDelCorte.ListaDeEspera;
            posicion.Reubicar(i + 1, ubicacion);
        }

        // Mantiene la lista interna en el nuevo orden: Seleccionadas/ParaListaDeEspera la exponen tal cual.
        _posiciones.Clear();
        _posiciones.AddRange(ordenFinal);

        var dentroFinal = _posiciones
            .Where(p => p.Ubicacion == UbicacionRespectoDelCorte.DentroDelCorte)
            .OrderBy(p => p.Posicion)
            .ToList();
        LineaDeCorte = dentroFinal.Count == 0
            ? LineaDeCorte.SinSeleccionados()
            : new LineaDeCorte(
                dentroFinal[^1].Posicion,
                dentroFinal.Count,
                Dinero.Sumar(dentroFinal.Select(p => p.MontoEstimado)));

        var justificaciones = seleccionadas
            .Select(s => new JustificacionDeDecision(s.PostulacionId, s.Justificacion.Texto))
            .ToList();

        var resolucion = new ResolucionDeCasoLimite(
            decisor.UsuarioId,
            decisor.Rol,
            justificaciones.Select(j => j.PostulacionId).ToList(),
            justificaciones.ToDictionary(j => j.PostulacionId, j => j.Justificacion),
            justificacionGeneral,
            ahora);
        caso.MarcarResuelto(resolucion);

        var ordenFinalListaDeEspera = _posiciones
            .Where(p => p.Ubicacion == UbicacionRespectoDelCorte.ListaDeEspera)
            .OrderBy(p => p.Posicion)
            .Select(p => p.PostulacionId)
            .ToList();

        Registrar(new CasoLimiteResuelto(
            CicloId,
            ProgramaId,
            caso.Id,
            caso.Tipo,
            decisor.UsuarioId,
            decisor.Rol,
            caso.PostulacionesInvolucradas.ToList(),
            resolucion.Seleccionadas,
            justificaciones,
            justificacionGeneral,
            ordenFinalListaDeEspera,
            ahora));
    }

    private static bool EsPermutacion(
        IReadOnlyList<PostulacionId> propuesta, IReadOnlyList<PostulacionId> esperadas) =>
        propuesta.Count == esperadas.Count
        && propuesta.Distinct().Count() == propuesta.Count
        && propuesta.All(esperadas.Contains)
        && esperadas.All(propuesta.Contains);

    /// <summary>Emite definitivamente el ranking del ciclo (HU-20 pasos 8 a 10, CA-20.5 a CA-20.7, RN-03, RF-29).</summary>
    public Result Emitir(
        VigenciaDeListaDeEspera vigencia, UsuarioId coordinadorId, DateTimeOffset ahora,
        Guid? periodoAcademicoId = null)
    {
        if (Estado == EstadoRanking.Emitido)
            return RankingErrors.YaEmitido;

        var discrepanciasPendientes = _posiciones
            .Where(p => p.TieneDiscrepanciaSinResolver)
            .Select(p => p.NombreDelPostulante)
            .ToList();
        if (discrepanciasPendientes.Count > 0)
            return RankingErrors.DiscrepanciasPendientes(discrepanciasPendientes);

        var empatesPendientes = _casosLimite.Where(c => c.BloqueaEmision).ToList();
        if (empatesPendientes.Count > 0)
        {
            var nombresPorId = _posiciones.ToDictionary(p => p.PostulacionId, p => p.NombreDelPostulante);
            var nombres = empatesPendientes
                .SelectMany(c => c.PostulacionesInvolucradas)
                .Distinct()
                .Select(id => nombresPorId.GetValueOrDefault(id, id.ToString()))
                .ToList();
            return RankingErrors.EmpatesEnLineaDeCorte(nombres);
        }

        Estado = EstadoRanking.Emitido;
        VigenciaListaDeEspera = vigencia;
        EmitidoEn = ahora;
        PeriodoAcademicoId = periodoAcademicoId;

        var seleccionadas = Seleccionadas.Select(p => p.PostulacionId).ToList();
        var listaDeEspera = ParaListaDeEspera.Select(p => p.PostulacionId).ToList();
        var rechazadas = BajoPuntajeMinimo.Select(p => p.PostulacionId).ToList();

        Registrar(new RankingEmitido(
            CicloId,
            ProgramaId,
            coordinadorId,
            LineaDeCorte.UltimaPosicionDentro,
            LineaDeCorte.CupoUsado,
            LineaDeCorte.PresupuestoUsado.Valor,
            seleccionadas,
            listaDeEspera,
            rechazadas,
            vigencia.Hasta,
            ahora)
        {
            DetalleSeleccionadas = DetalleSeleccionadas
        });

        if (PuntajeMinimoAplicado is { } minimo)
        {
            foreach (var pos in BajoPuntajeMinimo)
            {
                Registrar(new PostulacionRechazada(
                    CicloId,
                    ProgramaId,
                    pos.PostulacionId,
                    pos.PostulanteId,
                    pos.PuntajeConsolidado.Valor,
                    minimo,
                    ahora));
            }
        }

        return Result.Exito();
    }

    private Result AplicarConsolidacion(
        CicloDeEvaluacion ciclo,
        IReadOnlyList<PostulacionAConsolidar> postulaciones,
        CondicionesDeOtorgamiento condiciones,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        DateTimeOffset ahora)
    {
        var calculado = CalcularYReemplazar(
            ciclo, postulaciones, condiciones, servicioDeConsolidacion, politicaDeLineaDeCorte, ahora);
        if (calculado.EsFallo)
            return calculado.Error;

        RegistrarEventosDeConsolidacion(calculado.Valor, ciclo.Rubrica, ahora);
        return Result.Exito();
    }

    /// <summary>
    /// Primera fase de la consolidación (HU-20 pasos 2 a 6): calcula, reemplaza posiciones y casos límite y fija el
    /// corte. No registra eventos; los emite <see cref="RegistrarEventosDeConsolidacion"/> desde el estado final.
    /// </summary>
    private Result<IReadOnlyList<ResultadoDeConsolidacion>> CalcularYReemplazar(
        CicloDeEvaluacion ciclo,
        IReadOnlyList<PostulacionAConsolidar> postulaciones,
        CondicionesDeOtorgamiento condiciones,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        DateTimeOffset ahora)
    {
        var resueltasPrevias = _posiciones
            .Where(p => p.Discrepancia is { Resuelta: true })
            .ToDictionary(p => p.PostulacionId, p => p.Discrepancia!);

        var consolidados = servicioDeConsolidacion.Consolidar(postulaciones, ciclo.Rubrica, resueltasPrevias);
        if (consolidados.EsFallo)
            return consolidados.Error;

        var resultadoCorte = politicaDeLineaDeCorte.Aplicar(consolidados.Valor, condiciones, ciclo.Rubrica.PuntajeMinimo);

        Condiciones = condiciones;
        LineaDeCorte = resultadoCorte.LineaDeCorte;
        PuntajeMinimoAplicado = ciclo.Rubrica.PuntajeMinimo?.Valor;
        Alerta = resultadoCorte.Alerta;
        ConsolidadoEn = ahora;

        _posiciones.Clear();
        _posiciones.AddRange(resultadoCorte.Posiciones);

        _casosLimite.Clear();
        _casosLimite.AddRange(resultadoCorte.CasosLimite);

        return Result.Exito(consolidados.Valor);
    }

    /// <summary>
    /// Segunda fase de la consolidación (HU-20 paso 7, HU-21 CA-21.4, HU-22 RD-95): registra
    /// <see cref="RankingConsolidado"/> y <see cref="DiscrepanciaDetectada"/> a partir de las discrepancias que siguen
    /// pendientes en el estado final, de modo que una postulación resuelta en la misma operación no genera alertas.
    /// </summary>
    private void RegistrarEventosDeConsolidacion(
        IReadOnlyList<ResultadoDeConsolidacion> consolidados, Rubrica rubrica, DateTimeOffset ahora)
    {
        var pendientes = _posiciones
            .Where(p => p.TieneDiscrepanciaSinResolver)
            .ToDictionary(p => p.PostulacionId, p => p.Discrepancia!);

        var discrepanciasNuevas = consolidados
            .Where(r => pendientes.ContainsKey(r.PostulacionId))
            .ToList();

        var umbralAplicado = rubrica.Umbral;
        var resumenDeDiscrepancias = umbralAplicado is { } umbralDelResumen
            ? discrepanciasNuevas
                .Select(d => new ResumenDeDiscrepancia(
                    d.PostulacionId,
                    d.NombreDelPostulante,
                    pendientes[d.PostulacionId].Diferencia,
                    umbralDelResumen.Puntos))
                .ToList()
            : [];

        Registrar(new RankingConsolidado(
            CicloId,
            ProgramaId,
            _posiciones.Count,
            LineaDeCorte.UltimaPosicionDentro,
            discrepanciasNuevas.Count,
            _casosLimite.Count,
            ahora)
        {
            Discrepancias = resumenDeDiscrepancias
        });

        if (umbralAplicado is { } umbral)
        {
            foreach (var d in discrepanciasNuevas)
            {
                Registrar(new DiscrepanciaDetectada(
                    CicloId,
                    ProgramaId,
                    d.PostulacionId,
                    d.PuntajesOriginales,
                    pendientes[d.PostulacionId].Diferencia,
                    umbral.Puntos,
                    ahora));
            }
        }
    }
}
