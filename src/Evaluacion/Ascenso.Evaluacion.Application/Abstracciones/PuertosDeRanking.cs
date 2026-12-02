using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Abstracciones;

public interface ICoordinacionDeEmision
{
    Task<Result> ReservarAsync(Guid programa, Guid ciclo, IReadOnlyList<Guid> postulaciones, CancellationToken ct);
}

/// <summary>Repositorio del agregado <see cref="Ranking"/> (1:1 con <see cref="CicloId"/>).</summary>
public interface IRankingRepository
{
    Task<Ranking?> ObtenerDelCiclo(CicloId cicloId, CancellationToken ct = default);
    void Agregar(Ranking ranking);
}

/// <summary>Lado de lectura del ranking (CQRS, AsNoTracking).</summary>
public interface ILecturaDeRanking
{
    Task<RankingDto?> Obtener(CicloId cicloId, CancellationToken ct = default);
}

/// <summary>Cupo del ciclo, presupuesto disponible y monto estimado por postulación desde el Área 3.</summary>
public sealed record CondicionesDelCicloExterno(
    int CupoDelCiclo,
    Dinero PresupuestoDisponible,
    IReadOnlyDictionary<PostulacionId, Dinero> MontosEstimados);

/// <summary>
/// Puerto ACL hacia el contexto de Programas y Fondos (Área 3, D-A2-08, decisión 11 de 18).
/// </summary>
public interface ICondicionesDelPrograma
{
    Task<Result<CondicionesDelCicloExterno>> ObtenerDelCiclo(
        ProgramaId programaId,
        CicloId cicloId,
        IReadOnlyCollection<PostulacionId> postulaciones,
        CancellationToken ct = default);
}
