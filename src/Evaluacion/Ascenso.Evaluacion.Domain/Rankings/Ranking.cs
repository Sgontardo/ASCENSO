using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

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
        UbicacionRespectoDelCorte ubicacion)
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

    public bool TieneDiscrepanciaSinResolver => Discrepancia is { Resuelta: false };

    internal static PosicionEnRanking Crear(int posicion, ResultadoDeConsolidacion r, UbicacionRespectoDelCorte ubicacion) =>
        new(posicion, r.PostulacionId, r.PostulanteId, r.NombreDelPostulante, r.RecibidaEn,
            r.PuntajeConsolidado, r.MontoEstimado, r.Discrepancia, ubicacion);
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

    /// <summary>Solo Empate sin resolver bloquea la emisión; PresupuestoInsuficiente es informativo/opcional (RD-84).</summary>
    public bool BloqueaEmision => Tipo == TipoDeCasoLimite.Empate && !Resuelto;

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

    public IReadOnlyList<PosicionEnRanking> Posiciones => _posiciones.AsReadOnly();
    public IReadOnlyList<CasoLimite> CasosLimite => _casosLimite.AsReadOnly();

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

    /// <summary>Emite definitivamente el ranking del ciclo (HU-20 pasos 8 a 10, CA-20.5 a CA-20.7, RN-03, RF-29).</summary>
    public Result Emitir(VigenciaDeListaDeEspera vigencia, UsuarioId coordinadorId, DateTimeOffset ahora)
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
            ahora));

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

        var discrepanciasNuevas = consolidados.Valor
            .Where(r => r.Discrepancia is { Resuelta: false })
            .ToList();

        var umbralAplicado = ciclo.Rubrica.Umbral;
        var resumenDeDiscrepancias = umbralAplicado is { } umbralDelResumen
            ? discrepanciasNuevas
                .Select(d => new ResumenDeDiscrepancia(
                    d.PostulacionId,
                    d.NombreDelPostulante,
                    d.Discrepancia!.Diferencia,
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
                    d.Discrepancia!.Diferencia,
                    umbral.Puntos,
                    ahora));
            }
        }

        return Result.Exito();
    }
}
