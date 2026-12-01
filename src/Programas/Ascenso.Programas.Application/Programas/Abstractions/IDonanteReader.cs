namespace Ascenso.Programas.Application.Programas.Abstractions;

/// <summary>
/// Puerto de lectura para validar donantes registrados y su estado (2.1.3).
/// </summary>
/// <summary>
/// Lectura de donantes para el registro de programas (HU-26). HU-29: lo implementa el agregado Donante real.
/// <c>ObtenerActivosAsync</c> devuelve solo los registrados y Activos; <c>ObtenerInactivosAsync</c>, los registrados Inactivos.
/// </summary>
public interface IDonanteReader
{
    Task<IReadOnlyList<Guid>> ObtenerInactivosAsync(IEnumerable<Guid> donantesIds, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> ObtenerActivosAsync(IEnumerable<Guid> donantesIds, CancellationToken ct = default);
}
