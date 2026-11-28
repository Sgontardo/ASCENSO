using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Comportamientos;

/// <summary>
/// Un comando = una transacción. Confirma solo si el Result es éxito; revierte si es fallo o hay excepción.
/// Un ErrorDeNegocioException (p. ej. unicidad al guardar) se convierte en Result de fallo.
/// Las consultas (que no son IComandoBase) pasan sin abrir transacción.
/// </summary>
public sealed class TransaccionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull, IRequest<TResponse>
    where TResponse : Result
{
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;

    public TransaccionBehavior(IUnidadDeTrabajo unidadDeTrabajo) => _unidadDeTrabajo = unidadDeTrabajo;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IComandoBase)
            return await next();

        await _unidadDeTrabajo.IniciarTransaccionAsync(cancellationToken);

        var revertida = false;
        try
        {
            var respuesta = await next();

            if (respuesta.EsFallo)
            {
                revertida = true;
                await _unidadDeTrabajo.RevertirAsync(cancellationToken);
                return respuesta;
            }

            await _unidadDeTrabajo.ConfirmarAsync(cancellationToken);
            return respuesta;
        }
        catch (ErrorDeNegocioException ex)
        {
            if (!revertida)
                await _unidadDeTrabajo.RevertirAsync(CancellationToken.None);
            return ResultadoDeFallo.Crear<TResponse>(ex.Error);
        }
        catch
        {
            // Si falla la bitácora (ConfirmarAsync) o el handler, no queda nada guardado.
            if (!revertida)
                await _unidadDeTrabajo.RevertirAsync(CancellationToken.None);
            throw;
        }
    }
}
