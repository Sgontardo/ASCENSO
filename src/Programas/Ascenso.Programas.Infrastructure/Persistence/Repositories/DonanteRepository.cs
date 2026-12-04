using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Donantes;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

/// <summary>
/// HU-29 (tarea 4.2): repositorio del agregado Donante. También implementa <see cref="IDonanteReader"/>, que la HU-26
/// usa para exigir donantes registrados y activos al registrar un programa.
/// </summary>
public sealed class DonanteRepository : IDonanteRepository, IDonanteReader
{
    private readonly BecasDbContext _context;

    public DonanteRepository(BecasDbContext context) => _context = context;

    public async Task AgregarAsync(Donante donante, CancellationToken ct = default)
        => await _context.Donantes.AddAsync(donante, ct);

    public Task<Donante?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => _context.Donantes.FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<Donante?> ObtenerPorIdentificacionAsync(string identificacionNormalizada, CancellationToken ct = default)
        => _context.Donantes.FirstOrDefaultAsync(d => d.Identificacion.Normalizada == identificacionNormalizada, ct);

    /// <summary>
    /// Búsqueda por nombre (sin distinguir mayúsculas) o por identificación (normalizada). Filtra en memoria porque el
    /// nombre es un Value Object convertido; el catálogo de donantes es pequeño. Con PostgreSQL se moverá a la consulta.
    /// </summary>
    public async Task<IReadOnlyList<Donante>> BuscarAsync(string? texto, CancellationToken ct = default)
    {
        var donantes = await _context.Donantes.AsNoTracking().ToListAsync(ct);
        var filtro = texto?.Trim() ?? string.Empty;
        var identificacion = new string(filtro.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        return donantes
            .Where(d => filtro.Length == 0
                        || d.Nombre.Valor.Contains(filtro, StringComparison.OrdinalIgnoreCase)
                        || (identificacion.Length > 0 && d.Identificacion.Normalizada.Contains(identificacion, StringComparison.Ordinal)))
            .OrderBy(d => d.Nombre.Valor, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<IReadOnlyList<Guid>> ObtenerActivosAsync(IEnumerable<Guid> donantesIds, CancellationToken ct = default)
        => IdsConEstadoAsync(donantesIds, EstadoDonante.Activo, ct);

    public Task<IReadOnlyList<Guid>> ObtenerInactivosAsync(IEnumerable<Guid> donantesIds, CancellationToken ct = default)
        => IdsConEstadoAsync(donantesIds, EstadoDonante.Inactivo, ct);

    private async Task<IReadOnlyList<Guid>> IdsConEstadoAsync(IEnumerable<Guid> donantesIds, EstadoDonante estado, CancellationToken ct)
    {
        var ids = donantesIds.Distinct().ToList();
        return await _context.Donantes
            .Where(d => ids.Contains(d.Id) && d.Estado == estado)
            .Select(d => d.Id)
            .ToListAsync(ct);
    }
}
