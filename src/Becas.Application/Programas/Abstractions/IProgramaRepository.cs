using Becas.Domain.Programas;

namespace Becas.Application.Programas.Abstractions;

/// <summary>
/// Puerto de persistencia para el agregado ProgramaDeBeca (2.1.1).
/// </summary>
public interface IProgramaRepository
{
    Task AgregarAsync(ProgramaDeBeca programa, CancellationToken ct = default);
    Task<ProgramaDeBeca?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExisteNombreAsync(Guid periodoInicioId, string nombre, CancellationToken ct = default);
}

/// <summary>
/// Alias / especialización para IProgramaRepository con el nombre explícito del agregado (HU-26).
/// </summary>
public interface IProgramaDeBecaRepository : IProgramaRepository
{
}
