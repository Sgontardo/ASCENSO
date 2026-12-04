using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

/// <summary>
/// HU-32: modelo de lectura del presupuesto (tabla <c>vista_presupuesto_de_programas</c>). Se proyecta dentro de la
/// transacción del comando: si el comando se revierte, la fila tampoco cambia.
/// </summary>
public sealed class VistaDePresupuesto : IVistaDePresupuesto
{
    private readonly BecasDbContext _context;

    public VistaDePresupuesto(BecasDbContext context) => _context = context;

    public async Task<PresupuestoDeProgramaDto?> ProyectarAsync(Guid programaId, DateTimeOffset ahora, CancellationToken ct = default)
    {
        // Primero el agregado rastreado (un programa recién registrado todavía no está en la base).
        var programa = _context.Programas.Local.FirstOrDefault(p => p.Id == programaId)
                       ?? await _context.Programas.Include(p => p.Aportes).Include(p => p.Ajustes).Include(p => p.Reservas)
                           .AsSplitQuery().FirstOrDefaultAsync(p => p.Id == programaId, ct);
        if (programa is null) return null;

        var dto = PresupuestoDeProgramaDto.Desde(programa, ahora);
        var fila = await _context.VistaDePresupuesto.FindAsync([programaId], ct);
        if (fila is null)
        {
            fila = new VistaPresupuestoDePrograma { ProgramaId = programaId };
            await _context.VistaDePresupuesto.AddAsync(fila, ct);
        }

        fila.Copiar(dto);
        return dto;
    }

    public async Task<IReadOnlyList<PresupuestoDeProgramaDto>> ListarAsync(Guid? coordinadorId, CancellationToken ct = default)
    {
        var filas = await _context.VistaDePresupuesto.AsNoTracking()
            .Where(f => coordinadorId == null || f.CoordinadorId == coordinadorId)
            .OrderBy(f => f.Nombre)
            .ToListAsync(ct);
        return filas.Select(f => f.ADto()).ToList();
    }

    public async Task<PresupuestoDeProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default)
        => (await _context.VistaDePresupuesto.AsNoTracking().FirstOrDefaultAsync(f => f.ProgramaId == programaId, ct))?.ADto();

    public async Task<IReadOnlyList<AporteDeDonanteDto>> AportesPorDonanteAsync(Guid programaId, CancellationToken ct = default)
    {
        var programa = await _context.Programas.AsNoTracking().Include(p => p.Aportes).Include(p => p.Ajustes)
            .AsSplitQuery().FirstOrDefaultAsync(p => p.Id == programaId, ct);
        if (programa is null) return [];

        var netos = programa.Aportes
            .GroupBy(a => a.DonanteId)
            .Select(g => (DonanteId: g.Key, Neto: g.Sum(a => programa.NetoDelAporte(a.Id).Valor)))
            .ToList();
        var ids = netos.Select(n => n.DonanteId).ToList();
        var nombres = (await _context.Donantes.AsNoTracking().Where(d => ids.Contains(d.Id)).ToListAsync(ct))
            .ToDictionary(d => d.Id, d => d.Nombre.Valor);

        return netos
            .Select(n => new AporteDeDonanteDto(n.DonanteId, nombres.GetValueOrDefault(n.DonanteId, "Donante no registrado"), n.Neto))
            .OrderByDescending(a => a.Neto)
            .ToList();
    }
}
