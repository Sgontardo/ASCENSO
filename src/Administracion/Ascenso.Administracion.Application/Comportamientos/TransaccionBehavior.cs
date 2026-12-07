using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using MediatR;

namespace Ascenso.Administracion.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) transaccional para los comandos: el cambio del agregado, la bitácora y el outbox se
/// confirman juntos o no se confirma nada. Un comando fallido no deja rastro.
/// Las consultas pasan sin transacción.
/// </summary>
public sealed class TransaccionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IUnidadDeTrabajo _unidad;

    public TransaccionBehavior(IUnidadDeTrabajo unidad) => _unidad = unidad;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not IComando)
            return await next();

        await using var transaccion = await _unidad.IniciarTransaccionAsync(ct);
        try
        {
            var respuesta = await next();

            if (respuesta is Result { EsFallo: true })
            {
                await transaccion.RevertirAsync(ct);
                return respuesta;
            }

            await _unidad.ConfirmarAsync(ct);
            await transaccion.CompletarAsync(ct);
            return respuesta;
        }
        catch (ConflictoDeConcurrenciaException)
        {
            await transaccion.RevertirAsync(ct);
            return FabricaDeResultados.Fallo<TResponse>(Error.ConflictoDeConcurrencia);
        }
        catch
        {
            await transaccion.RevertirAsync(ct);
            throw;
        }
    }
}
