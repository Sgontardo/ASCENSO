namespace Ascenso.Reporteria.Domain.Institucional;

/// <summary>Un periodo académico con sus fechas (del calendario del Área 7).</summary>
public sealed record PeriodoInstitucional(string Codigo, DateOnly Inicio, DateOnly Fin, Guid? Id = null)
{
    public bool Contiene(DateOnly dia) => dia >= Inicio && dia <= Fin;
}

// Hechos de las proyecciones, ya con la fecha en hora de la Fundación. Sin datos personales.

public sealed record HechoDePostulacion(Guid ProgramaId, Guid? UniversidadId, Guid? CarreraId, string Estado, DateOnly Fecha);

public sealed record HechoDeBeca(Guid ProgramaId, Guid? UniversidadId, Guid? CarreraId, string Estado, DateOnly Desde, DateOnly? Hasta);

public sealed record HechoDeAporte(Guid ProgramaId, decimal Monto, DateOnly Fecha, Guid? PeriodoAcademicoId);

public sealed record HechoDeDesembolso(Guid ProgramaId, Guid? UniversidadId, Guid? CarreraId, decimal Monto, DateOnly Fecha);

public sealed record HechosInstitucionales(
    IReadOnlyList<HechoDePostulacion> Postulaciones, IReadOnlyList<HechoDeBeca> Becas, IReadOnlyList<HechoDeAporte> Aportes,
    IReadOnlyList<HechoDeDesembolso> Desembolsos);

/// <summary>
/// Totales de una fila. El presupuesto gestionado es la suma de aportes (RD-09), que son por programa: al filtrar o
/// agrupar por universidad o carrera no se puede repartir y queda vacío.
/// </summary>
public sealed record TotalesInstitucionales(
    IReadOnlyDictionary<string, int> PostulacionesPorEstado, int Postulaciones, int BecariosActivos, decimal? PresupuestoGestionado,
    decimal PresupuestoDesembolsado);

public sealed record FilaInstitucional(string Clave, TotalesInstitucionales Totales);

public sealed record ConsolidadoInstitucional(TotalesInstitucionales Totales, IReadOnlyList<FilaInstitucional> Filas);

/// <summary>
/// Calcula el consolidado sobre los hechos proyectados (CQRS, RN-23): filtra por programa, universidad, carrera y
/// periodo y agrupa. Sin datos, todo en cero (FA-2). Una beca cuenta como becario activo en cada periodo en que estuvo
/// vigente y no está suspendida.
/// </summary>
public static class CalculadoraInstitucional
{
    public const string SinDato = "Sin dato";

    public static ConsolidadoInstitucional Calcular(HechosInstitucionales hechos, FiltrosInstitucionales filtros,
        PeriodoInstitucional? periodo, IReadOnlyList<PeriodoInstitucional> periodosParaAgrupar)
    {
        var gestionadoAplica = filtros.UniversidadId is null && filtros.CarreraId is null
                               && filtros.Agrupar is not (Agrupacion.Universidad or Agrupacion.Carrera);

        bool Coincide(Guid programa, Guid? universidad, Guid? carrera) =>
            (filtros.ProgramaId is null || filtros.ProgramaId == programa)
            && (filtros.UniversidadId is null || filtros.UniversidadId == universidad)
            && (filtros.CarreraId is null || filtros.CarreraId == carrera);

        var postulaciones = hechos.Postulaciones.Where(p => Coincide(p.ProgramaId, p.UniversidadId, p.CarreraId)).ToList();
        var becas = hechos.Becas.Where(b => Coincide(b.ProgramaId, b.UniversidadId, b.CarreraId) && b.Estado != "Suspendida").ToList();
        var aportes = gestionadoAplica
            ? hechos.Aportes.Where(a => filtros.ProgramaId is null || filtros.ProgramaId == a.ProgramaId).ToList()
            : new List<HechoDeAporte>();
        var desembolsos = hechos.Desembolsos.Where(d => Coincide(d.ProgramaId, d.UniversidadId, d.CarreraId)).ToList();

        if (periodo is not null)
        {
            postulaciones = postulaciones.Where(p => periodo.Contiene(p.Fecha)).ToList();
            becas = becas.Where(b => VigenteEn(b, periodo)).ToList();
            aportes = aportes.Where(a => DelPeriodo(a, periodo)).ToList();
            desembolsos = desembolsos.Where(d => periodo.Contiene(d.Fecha)).ToList();
        }

        var totales = Totalizar(postulaciones, becas, aportes, desembolsos, gestionadoAplica);
        var filas = filtros.Agrupar switch
        {
            Agrupacion.Programa => PorClave(postulaciones, becas, aportes, desembolsos, gestionadoAplica,
                p => p.ProgramaId.ToString(), b => b.ProgramaId.ToString(), a => a.ProgramaId.ToString(), d => d.ProgramaId.ToString()),
            Agrupacion.Universidad => PorClave(postulaciones, becas, aportes, desembolsos, false,
                p => Clave(p.UniversidadId), b => Clave(b.UniversidadId), _ => SinDato, d => Clave(d.UniversidadId)),
            Agrupacion.Carrera => PorClave(postulaciones, becas, aportes, desembolsos, false,
                p => Clave(p.CarreraId), b => Clave(b.CarreraId), _ => SinDato, d => Clave(d.CarreraId)),
            Agrupacion.Periodo => (periodo is null ? periodosParaAgrupar : new[] { periodo })
                .Select(per => new FilaInstitucional(per.Codigo, Totalizar(
                    postulaciones.Where(p => per.Contiene(p.Fecha)).ToList(),
                    becas.Where(b => VigenteEn(b, per)).ToList(),
                    aportes.Where(a => DelPeriodo(a, per)).ToList(),
                    desembolsos.Where(d => per.Contiene(d.Fecha)).ToList(), gestionadoAplica)))
                .ToList(),
            _ => new List<FilaInstitucional>()
        };
        return new ConsolidadoInstitucional(totales, filas);
    }

    private static List<FilaInstitucional> PorClave(List<HechoDePostulacion> postulaciones, List<HechoDeBeca> becas,
        List<HechoDeAporte> aportes, List<HechoDeDesembolso> desembolsos, bool gestionadoAplica,
        Func<HechoDePostulacion, string> deP, Func<HechoDeBeca, string> deB, Func<HechoDeAporte, string> deA,
        Func<HechoDeDesembolso, string> deD)
    {
        var claves = postulaciones.Select(deP).Concat(becas.Select(deB)).Concat(desembolsos.Select(deD))
            .Concat(gestionadoAplica ? aportes.Select(deA) : Enumerable.Empty<string>())
            .Distinct().OrderBy(c => c, StringComparer.Ordinal);
        return claves.Select(clave => new FilaInstitucional(clave, Totalizar(
            postulaciones.Where(p => deP(p) == clave).ToList(), becas.Where(b => deB(b) == clave).ToList(),
            aportes.Where(a => deA(a) == clave).ToList(), desembolsos.Where(d => deD(d) == clave).ToList(), gestionadoAplica))).ToList();
    }

    private static TotalesInstitucionales Totalizar(IReadOnlyCollection<HechoDePostulacion> postulaciones, IReadOnlyCollection<HechoDeBeca> becas,
        IReadOnlyCollection<HechoDeAporte> aportes, IReadOnlyCollection<HechoDeDesembolso> desembolsos, bool gestionadoAplica) =>
        new(postulaciones.GroupBy(p => p.Estado).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count()),
            postulaciones.Count, becas.Count, gestionadoAplica ? aportes.Sum(a => a.Monto) : null, desembolsos.Sum(d => d.Monto));

    private static bool VigenteEn(HechoDeBeca beca, PeriodoInstitucional periodo) =>
        beca.Desde <= periodo.Fin && (beca.Hasta is null || beca.Hasta >= periodo.Inicio);

    private static bool DelPeriodo(HechoDeAporte aporte, PeriodoInstitucional periodo) =>
        (periodo.Id is not null && aporte.PeriodoAcademicoId == periodo.Id) || periodo.Contiene(aporte.Fecha);

    private static string Clave(Guid? id) => id?.ToString() ?? SinDato;
}
