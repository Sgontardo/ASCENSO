using Becas.Application.Abstractions;
using Becas.Domain.Shared;
using MediatR;

namespace Becas.Application.Behaviors;

/// <summary>
/// Decorador transaccional que asegura que todo el comando y sus efectos secundarios se confirmen
/// o reviertan de forma atómica (2.5.5, RN-03 todo o nada).
/// </summary>
public sealed class TransaccionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand
{
    private readonly IUnitOfWork _uow;

    public TransaccionBehavior(IUnitOfWork uow)
    {
        _uow = uow;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        await using var tx = await _uow.BeginAsync(ct);
        try
        {
            var response = await next();

            if (response is Result { EsFallo: true })
            {
                await tx.RollbackAsync(ct);
                return response;
            }

            await _uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return response;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}
