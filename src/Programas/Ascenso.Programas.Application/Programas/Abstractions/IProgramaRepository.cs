using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Application.Programas.Abstractions;

public interface IProgramaRepository
{
    Task AgregarAsync(ProgramaDeBeca programa, CancellationToken ct = default);
    Task<ProgramaDeBeca?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExisteNombreAsync(Guid periodoInicioId, string nombre, CancellationToken ct = default);

    /// <summary>
    /// HU-28: programas en Pendiente de aprobación, del envío más antiguo al más reciente (bandeja de la Dirección).
    /// </summary>
    Task<IReadOnlyList<ProgramaDeBeca>> ObtenerPendientesDeAprobacionAsync(CancellationToken ct = default);
}

public interface IProgramaDeBecaRepository : IProgramaRepository
{
}
