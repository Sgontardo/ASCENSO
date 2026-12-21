using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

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
        return await Completos.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    private IQueryable<ProgramaDeBeca> Completos => _context.Programas
        .Include(p => p.Aportes)
        .Include(p => p.Ajustes)
        .Include(p => p.Reservas)
        .AsSplitQuery();

    /// <summary>
    /// HU-33 (paso 2, FA-3, CA-33.4): bloquea la fila del programa hasta el fin de la transacción del comando; una
    /// segunda reserva del mismo programa espera aquí y luego lee los datos ya confirmados. Requiere transacción
    /// abierta (la abre el <c>TransaccionBehavior</c>).
    /// </summary>
    public async Task<ProgramaDeBeca?> ObtenerParaReservarAsync(Guid id, CancellationToken ct = default)
    {
        var bloqueado = await _context.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM programas.programas_de_beca WHERE id = {id} FOR UPDATE")
            .ToListAsync(ct);
        if (bloqueado.Count == 0) return null;

        return await Completos.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    /// <summary>
    /// HU-28: bandeja de la Dirección. Filtra en la base por estado y ordena por fecha de envío en memoria
    /// (se conserva el orden en memoria de la etapa SQLite; con PostgreSQL puede moverse a la consulta sin cambiar el resultado).
    /// </summary>
    public async Task<IReadOnlyList<ProgramaDeBeca>> ObtenerPendientesDeAprobacionAsync(CancellationToken ct = default)
    {
        var pendientes = await Completos
            .Where(p => p.Estado == EstadoPrograma.PendienteDeAprobacion)
            .ToListAsync(ct);

        return pendientes.OrderBy(p => p.EnviadoAAprobacionEn).ToList();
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

    public async Task<IReadOnlyList<ProgramaDeBeca>> ObtenerVigentesConConfiguracionAsync(CancellationToken ct = default)
    {
        var vigentes = await Completos.AsNoTracking()
            .Where(p => p.Estado == EstadoPrograma.Vigente)
            .ToListAsync(ct);
        return vigentes.Where(p => p.Configuracion is not null).ToList();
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
