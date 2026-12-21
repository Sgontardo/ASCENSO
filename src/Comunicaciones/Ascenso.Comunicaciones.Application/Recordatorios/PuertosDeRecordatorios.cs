using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Recordatorios;

namespace Ascenso.Comunicaciones.Application.Recordatorios;

public interface IPlazosRepository
{
    Task<Plazo?> ObtenerAsync(PlazoId id, CancellationToken ct = default);

    /// <summary>Plazos de ese tipo y referencia que siguen Pendientes (normalmente uno).</summary>
    Task<IReadOnlyList<Plazo>> PendientesDeAsync(TipoDePlazo tipo, Guid referenciaId, CancellationToken ct = default);

    /// <summary>Solo comité: el plazo Pendiente que tiene esa evaluación entre sus pendientes.</summary>
    Task<IReadOnlyList<Plazo>> PendientesConEvaluacionAsync(Guid evaluacionId, CancellationToken ct = default);

    /// <summary>Solo comité: todos los plazos Pendientes de ese responsable, en cualquier programa o ciclo.</summary>
    Task<IReadOnlyList<Plazo>> PendientesDelComiteDelResponsableAsync(Guid responsableId, CancellationToken ct = default);

    /// <summary>Plazos Pendientes del becario (Compromiso, ReporteAcademico, VentanaDeRenovacion), filtrados por programa si se indica.</summary>
    Task<IReadOnlyList<Plazo>> PendientesDelBecarioAsync(Guid becarioId, Guid? programaId = null, CancellationToken ct = default);

    /// <summary>Si ya existe un plazo Cumplido de ese tipo y referencia (no debe reabrirse).</summary>
    Task<bool> ExisteCumplidoAsync(TipoDePlazo tipo, Guid referenciaId, CancellationToken ct = default);

    void Agregar(Plazo plazo);
}

/// <summary>Proyección local de becas vigentes para abrir plazos del Área 5 (sin consultar bases de otras áreas).</summary>
public sealed record BecaVigente(Guid BecaId, Guid BecarioId, Guid ProgramaId);

public interface IBecasVigentesParaPlazos
{
    /// <summary>Becas vigentes, filtrando por programa si se indica; null devuelve todas (apertura global).</summary>
    Task<IReadOnlyList<BecaVigente>> VigentesAsync(Guid? programaId, CancellationToken ct = default);
}

public interface IPoliticasDeComunicacionRepository
{
    Task<PoliticaDeComunicacion?> ObtenerAsync(Guid programaId, CancellationToken ct = default);
    void Agregar(PoliticaDeComunicacion politica);
}

public interface ILecturaDePlazos
{
    /// <summary>Ids de los plazos Pendientes cuya fecha límite no pasó: los del comité o todos los demás.</summary>
    Task<IReadOnlyList<PlazoId>> PendientesAsync(DateTimeOffset ahora, bool delComite, CancellationToken ct = default);

    /// <summary>Solo comité: plazos con asignaciones todavía sin avisar.</summary>
    Task<IReadOnlyList<PlazoId>> ConAvisoPendienteAsync(CancellationToken ct = default);
}

/// <summary>Fechas en la zona horaria de la Fundación (las antelaciones se cuentan en días de la Fundación).</summary>
public interface IHorarioDeLaFundacion
{
    DateOnly Hoy { get; }
    DateTimeOffset ALaHoraLocal(DateTimeOffset momento);

    /// <summary>Las 23:59 del día indicado en la zona horaria de la Fundación, convertidas a UTC (fecha inclusiva).</summary>
    DateTimeOffset FinDelDiaLocal(DateOnly fecha);

    /// <summary>Feriados configurados de la Fundación (fechas que no cuentan como días hábiles).</summary>
    IReadOnlySet<DateOnly> Feriados => FeriadosDeLaFundacion.Ninguno;
}

/// <summary>Conjunto vacío compartido para la implementación por defecto de <see cref="IHorarioDeLaFundacion.Feriados"/>.</summary>
public static class FeriadosDeLaFundacion
{
    public static readonly IReadOnlySet<DateOnly> Ninguno = new HashSet<DateOnly>();
}

public sealed record PoliticaDeComunicacionDto(Guid ProgramaId, IReadOnlyList<int> AntelacionesDeHoy,
    IReadOnlyList<int> Antelaciones, DateOnly? VigenteDesde, IReadOnlyList<int> AntelacionesDelComite, int DiasSinRespuesta);
