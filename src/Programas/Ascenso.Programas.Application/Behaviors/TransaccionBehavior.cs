using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Behaviors;

/// <summary>
/// Decorador transaccional que asegura que todo el comando y sus efectos secundarios se confirmen
/// o reviertan de forma atómica (2.5.5, RN-03 todo o nada). Al revertir ejecuta las compensaciones registradas
/// (efectos fuera de la base, como un documento ya guardado; design HU-30, decisión 3).
/// </summary>
public sealed class TransaccionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand
{
    private readonly IUnitOfWork _uow;
    private readonly ICompensaciones? _compensaciones;

    public TransaccionBehavior(IUnitOfWork uow, ICompensaciones? compensaciones = null)
    {
        _uow = uow;
        _compensaciones = compensaciones;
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
                await RevertirAsync(tx, ct);
                return response;
            }

            await _uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return response;
        }
        catch (ConflictoDeConcurrenciaException)
        {
            // HU-28: dos decisiones simultáneas sobre la misma versión → solo una se aplica; la otra recibe 409.
            await RevertirAsync(tx, ct);
            return FabricaDeRespuestas.Fallo<TResponse>(ConflictoDeConcurrenciaException.Conflicto);
        }
        catch (IdentificacionDuplicadaException ex)
        {
            // HU-29 y HU-30: dos altas simultáneas con la misma identificación → la segunda recibe el duplicado (409).
            await RevertirAsync(tx, ct);
            return FabricaDeRespuestas.Fallo<TResponse>(ex.Error ?? Domain.Donantes.DonanteErrors.IdentificacionDuplicada(null));
        }
        catch
        {
            await RevertirAsync(tx, ct);
            throw;
        }
    }

    private async Task RevertirAsync(ITransaction tx, CancellationToken ct)
    {
        await tx.RollbackAsync(ct);
        if (_compensaciones is not null)
            await _compensaciones.EjecutarAsync(ct);
    }
}
