using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Abstracciones;

/// <summary>Lado de lectura (CQRS) de la bandeja "Desembolsos por resolver" y del total desembolsado (HU-44 FA-5, CA-44.6).</summary>
public interface IDesembolsosPorResolverQueries
{
    Task<IReadOnlyList<DesembolsoPorResolverDto>> ObtenerPorResolverAsync(Guid? programaId, CancellationToken ct);

    /// <summary>Total efectivamente pagado (Pagados menos Devueltos; los Fallidos nunca suman, CA-44.6).</summary>
    Task<MontoDesembolsadoDto> ObtenerTotalDesembolsadoAsync(Guid? programaId, BecaId? becaId, CancellationToken ct);
}
