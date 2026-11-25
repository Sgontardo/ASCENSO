using Becas.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Becas.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly BecasDbContext _context;

    public UnitOfWork(BecasDbContext context)
    {
        _context = context;
    }

    public async Task<ITransaction> BeginAsync(CancellationToken ct = default)
    {
        // Si el proveedor soporta transacciones relacionales (Sqlite, Postgres, etc.)
        if (_context.Database.IsRelational())
        {
            var dbTx = await _context.Database.BeginTransactionAsync(ct);
            return new EfTransaction(dbTx);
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
        catch (DbUpdateException ex) when (EsIdentificacionDuplicada(ex))
        {
            // HU-29 (CA-29.1): dos altas simultáneas con la misma identificación; decide el índice único.
            throw new IdentificacionDuplicadaException("Ya existe un donante con esa identificación.", ex);
        }
    }

    /// <summary>
    /// SQLite informa la columna (<c>Donantes.IdentificacionNormalizada</c>) y PostgreSQL el índice
    /// (<c>IX_Donantes_IdentificacionNormalizada</c>); ambos mensajes contienen el nombre de la columna.
    /// </summary>
    private static bool EsIdentificacionDuplicada(DbUpdateException ex)
        => (ex.InnerException?.Message ?? ex.Message).Contains("IdentificacionNormalizada", StringComparison.Ordinal);

    private sealed class EfTransaction : ITransaction
    {
        private readonly IDbContextTransaction _tx;

        public EfTransaction(IDbContextTransaction tx) => _tx = tx;

        public Task CommitAsync(CancellationToken ct = default) => _tx.CommitAsync(ct);

        public Task RollbackAsync(CancellationToken ct = default) => _tx.RollbackAsync(ct);

        public ValueTask DisposeAsync() => _tx.DisposeAsync();
    }

    private sealed class InMemoryTransaction : ITransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
