using Ascenso.Reporteria.Domain.Institucional;

namespace Ascenso.Reporteria.Domain.Indicadores;

// Panel de indicadores (HU-80; docs/ddd/area-7/11-modelo-de-lectura-panel-de-indicadores.md). Modelo de lectura: no
// tiene comandos ni bitácora y nunca decide operaciones (RN-23).

public enum IndicadorDelPanel
{
    PostulantesActivos,
    TasaDeAprobacion,
    Presupuesto,
    BecariosEnRiesgo
}

public sealed record PostulacionDelPanel(Guid PostulacionId, Guid ProgramaId, Guid? CicloId, Guid? UniversidadId, string Estado, DateOnly Fecha);

public sealed record PresupuestoDelPanel(Guid ProgramaId, decimal Total, decimal Comprometido, decimal Desembolsado);

public sealed record BecaDelPanel(
    Guid BecaId, Guid ProgramaId, Guid? UniversidadId, Guid? CarreraId, string Estado, DateOnly Desde, DateOnly? Hasta,
    bool PermanenciaIncumplida, bool CompromisoVencido, bool ReporteVencido);

public sealed record HechosDelPanel(
    IReadOnlyList<PostulacionDelPanel> Postulaciones, IReadOnlyList<PresupuestoDelPanel> Presupuestos, IReadOnlyList<BecaDelPanel> Becas);

public sealed record FiltrosDelPanel(Guid? ProgramaId, Guid? UniversidadId);

public sealed record ActivosDelCiclo(Guid? CicloId, Guid ProgramaId, int Activos);

public sealed record TasaDeAprobacion(int Otorgadas, int ConDecisionFinal)
{
    /// <summary>Porcentaje con un decimal; sin decisiones no hay tasa ("Sin datos").</summary>
    public decimal? Porcentaje => ConDecisionFinal == 0 ? null : Math.Round(100m * Otorgadas / ConDecisionFinal, 1);
}

public sealed record PresupuestoDelPrograma(Guid ProgramaId, decimal Total, decimal Comprometido, decimal Desembolsado)
{
    public decimal Disponible => Total - Comprometido;
}

public sealed record BecaEnRiesgo(Guid BecaId, Guid ProgramaId, Guid? UniversidadId, Guid? CarreraId, string Estado, IReadOnlyList<string> Motivos);

public sealed record PanelDeIndicadores(
    IReadOnlyList<ActivosDelCiclo> ActivosPorCiclo, TasaDeAprobacion Tasa, IReadOnlyList<PresupuestoDelPrograma> Presupuesto,
    IReadOnlyList<BecaEnRiesgo> BecariosEnRiesgo, IReadOnlyList<PostulacionDelPanel> PostulacionesActivas,
    IReadOnlyList<PostulacionDelPanel> Decisiones)
{
    public int PostulantesActivos => ActivosPorCiclo.Sum(c => c.Activos);

    public bool SinDatos => ActivosPorCiclo.Count == 0 && Tasa.ConDecisionFinal == 0 && Presupuesto.Count == 0 && BecariosEnRiesgo.Count == 0;
}

/// <summary>Las fórmulas del panel, sin base de datos.</summary>
public static class CalculadoraDelPanel
{
    public const string MotivoPermanencia = "Permanencia no cumple";
    public const string MotivoCompromiso = "Compromiso vencido";
    public const string MotivoReporte = "Reporte académico vencido";

    private static readonly HashSet<string> EstadosActivosDePostulacion = new(StringComparer.Ordinal) { "Recibida", "EnVerificacion", "EnEvaluacion" };
    private static readonly HashSet<string> DecisionesFinales = new(StringComparer.Ordinal) { "Otorgada", "Rechazada", "NoElegible" };

    /// <summary>Estado activo de la beca (RD-15): Otorgada, Activa o Suspendida. Concluida y Revocada nunca.</summary>
    private static readonly HashSet<string> EstadosActivosDeBeca = new(StringComparer.Ordinal) { "Otorgada", "Activa", "Suspendida" };

    public static PanelDeIndicadores Calcular(HechosDelPanel hechos, FiltrosDelPanel filtros, PeriodoInstitucional periodo)
    {
        bool Coincide(Guid programa, Guid? universidad) =>
            (filtros.ProgramaId is null || filtros.ProgramaId == programa)
            && (filtros.UniversidadId is null || filtros.UniversidadId == universidad);

        var postulaciones = hechos.Postulaciones.Where(p => Coincide(p.ProgramaId, p.UniversidadId) && periodo.Contiene(p.Fecha)).ToList();
        var activas = postulaciones.Where(p => EstadosActivosDePostulacion.Contains(p.Estado)).ToList();
        var porCiclo = activas.GroupBy(p => (p.CicloId, p.ProgramaId))
            .Select(g => new ActivosDelCiclo(g.Key.CicloId, g.Key.ProgramaId, g.Count()))
            .OrderByDescending(c => c.Activos).ThenBy(c => c.ProgramaId).ToList();
        var decisiones = postulaciones.Where(p => DecisionesFinales.Contains(p.Estado)).ToList();
        var tasa = new TasaDeAprobacion(decisiones.Count(p => p.Estado == "Otorgada"), decisiones.Count);

        // El presupuesto es del programa, no de una universidad: con ese filtro no se muestra.
        var presupuesto = filtros.UniversidadId is not null
            ? new List<PresupuestoDelPrograma>()
            : hechos.Presupuestos.Where(p => filtros.ProgramaId is null || filtros.ProgramaId == p.ProgramaId)
                .Select(p => new PresupuestoDelPrograma(p.ProgramaId, p.Total, p.Comprometido, p.Desembolsado))
                .OrderBy(p => p.ProgramaId).ToList();

        var enRiesgo = hechos.Becas
            .Where(b => Coincide(b.ProgramaId, b.UniversidadId) && EstadosActivosDeBeca.Contains(b.Estado)
                        && b.Desde <= periodo.Fin && (b.Hasta is null || b.Hasta >= periodo.Inicio))
            .Select(b => new BecaEnRiesgo(b.BecaId, b.ProgramaId, b.UniversidadId, b.CarreraId, b.Estado, Motivos(b)))
            .Where(b => b.Motivos.Count > 0).ToList();

        return new PanelDeIndicadores(porCiclo, tasa, presupuesto, enRiesgo, activas, decisiones);
    }

    private static IReadOnlyList<string> Motivos(BecaDelPanel b)
    {
        var motivos = new List<string>();
        if (b.PermanenciaIncumplida) motivos.Add(MotivoPermanencia);
        if (b.CompromisoVencido) motivos.Add(MotivoCompromiso);
        if (b.ReporteVencido) motivos.Add(MotivoReporte);
        return motivos;
    }
}
