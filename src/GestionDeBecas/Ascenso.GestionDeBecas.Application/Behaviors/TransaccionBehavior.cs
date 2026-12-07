using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Behaviors;

/// <summary>
/// Envuelve únicamente los comandos (<see cref="IComandoTransaccional"/>) en una transacción de
/// <see cref="IUnidadDeTrabajo"/>. Si el comando devuelve fallo o lanza excepción, revierte sin confirmar.
/// </summary>
public sealed class TransaccionBehavior<TRequest, TResponse>(IUnidadDeTrabajo unidadDeTrabajo)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not IComandoTransaccional)
            return await next();

        await unidadDeTrabajo.IniciarTransaccionAsync(cancellationToken);

        try
        {
            var respuesta = await next();
            if (respuesta is Result { EsFallo: true })
            {
                await unidadDeTrabajo.RevertirAsync(cancellationToken);
                return respuesta;
            }

            await unidadDeTrabajo.ConfirmarAsync(cancellationToken);
            return respuesta;
        }
        catch
        {
            await unidadDeTrabajo.RevertirAsync(cancellationToken);
            throw;
        }
    }
}
