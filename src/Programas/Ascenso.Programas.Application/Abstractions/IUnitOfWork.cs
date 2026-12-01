namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Representa una transacción asíncrona descartable (RN-03, todo o nada).
/// </summary>
public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

/// <summary>
/// Puerto de unidad de trabajo para delimitar transacciones atómicas (2.1.5).
/// </summary>
public interface IUnitOfWork
{
    Task<ITransaction> BeginAsync(CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
