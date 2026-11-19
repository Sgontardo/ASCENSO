using Becas.Application.Programas.Abstractions;
using Becas.Domain.Programas;
using Microsoft.EntityFrameworkCore;

namespace Becas.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repositorio de EF Core para el agregado ProgramaDeBeca (3.1.5).
/// Cumple con IProgramaRepository y IProgramaDeBecaRepository.
/// </summary>
public class ProgramaRepository : IProgramaDeBecaRepository
{
    private readonly BecasDbContext _context;

    public ProgramaRepository(BecasDbContext context)
    {
        _context = context;
    }

    public async Task AgregarAsync(ProgramaDeBeca programa, CancellationToken ct = default)
    {
        await _context.Programas.AddAsync(programa, ct);
    }

    public async Task<ProgramaDeBeca?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Programas
            .Include(p => p.Aportes)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<bool> ExisteNombreAsync(
        Guid periodoInicioId,
        string nombre,
        CancellationToken ct = default)
    {
        var nombreNormalizado = nombre.Trim().ToLowerInvariant();

        return await _context.Programas.AnyAsync(
            p => p.PeriodoInicioId == periodoInicioId &&
                 EF.Property<string>(p, "NombreNormalizado") == nombreNormalizado,
            ct);
    }
}

/// <summary>
/// Clase explícita con el nombre exacto solicitado en el prompt: ProgramaDeBecaRepository.
/// </summary>
public sealed class ProgramaDeBecaRepository : ProgramaRepository
{
    public ProgramaDeBecaRepository(BecasDbContext context) : base(context)
    {
    }
}
