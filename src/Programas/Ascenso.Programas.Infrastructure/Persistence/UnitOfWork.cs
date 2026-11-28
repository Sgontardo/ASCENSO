using Ascenso.Programas.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Ascenso.Programas.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly BecasDbContext _context;

    public UnitOfWork(BecasDbContext context)
    {
        _context = context;
    }

    public async Task<ITransaction> BeginAsync(CancellationToken ct = default)
    {
        // Si el proveedor soporta transacciones relacionales (PostgreSQL)
        if (_context.Database.IsRelational())
        {
            var dbTx = await _context.Database.BeginTransactionAsync(ct);
            return new EfTransaction(dbTx, _context);
        }

        // Proveedor en memoria no soporta BeginTransactionAsync
        return new InMemoryTransaction();
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // HU-28: otra operación cambió el mismo agregado (token VersionDeRevision); TransaccionBehavior → 409.
            throw new ConflictoDeConcurrenciaException("Otra operación modificó el mismo programa al mismo tiempo.", ex);
        }
        catch (DbUpdateException ex) when (EsViolacionDe(ex, BecasDbContext.IndiceIdentificacionDeUniversidad))
        {
            // HU-30 (CA-30.2): dos registros simultáneos con el mismo RIF; decide el índice único.
            throw new IdentificacionDuplicadaException("Ya existe una universidad aliada con ese RIF.", ex,
                Domain.Universidades.UniversidadErrors.IdentificacionDuplicada(null));
        }
        catch (DbUpdateException ex) when (EsViolacionDe(ex, BecasDbContext.IndiceOfertaVigentePorPostulacion))
        {
            // HU-34 (INV-OFE-02): dos emisiones simultáneas para la misma postulación; decide el índice único parcial.
            throw new IdentificacionDuplicadaException("La postulación ya tiene una oferta vigente.", ex,
                Domain.Ofertas.OfertaErrors.YaExisteParaLaPostulacion);
        }
        catch (DbUpdateException ex) when (EsIdentificacionDuplicada(ex))
        {
            // HU-29 (CA-29.1): dos altas simultáneas con la misma identificación; decide el índice único.
            throw new IdentificacionDuplicadaException("Ya existe un donante con esa identificación.", ex);
        }
    }

    /// <summary>
    /// PostgreSQL informa la violación de unicidad con el código 23505 y el nombre del índice
    /// (<see cref="BecasDbContext.IndiceIdentificacionDelDonante"/>).
    /// </summary>
    private static bool EsViolacionDe(DbUpdateException ex, string indice)
        => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
           && string.Equals(pg.ConstraintName, indice, StringComparison.OrdinalIgnoreCase);

    private static bool EsIdentificacionDuplicada(DbUpdateException ex)
        => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
           && string.Equals(pg.ConstraintName, BecasDbContext.IndiceIdentificacionDelDonante, StringComparison.OrdinalIgnoreCase);

    private sealed class EfTransaction : ITransaction
    {
        private readonly IDbContextTransaction _tx;
        private readonly DbContext _context;

        public EfTransaction(IDbContextTransaction tx, DbContext context)
        {
            _tx = tx;
            _context = context;
        }

        public Task CommitAsync(CancellationToken ct = default) => _tx.CommitAsync(ct);

        /// <summary>HU-34 (design decisión 4): nada de un comando revertido queda rastreado para el siguiente.</summary>
        public async Task RollbackAsync(CancellationToken ct = default)
        {
            await _tx.RollbackAsync(ct);
            _context.ChangeTracker.Clear();
        }

        public ValueTask DisposeAsync() => _tx.DisposeAsync();
    }

    private sealed class InMemoryTransaction : ITransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
