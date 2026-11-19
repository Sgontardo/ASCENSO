namespace Becas.Application.Programas.Abstractions;

/// <summary>
/// Puerto de lectura para validar donantes registrados y su estado (2.1.3).
/// </summary>
public interface IDonanteReader
{
    Task<IReadOnlyList<Guid>> ObtenerInactivosAsync(IEnumerable<Guid> donantesIds, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> ObtenerActivosAsync(IEnumerable<Guid> donantesIds, CancellationToken ct = default);
}
