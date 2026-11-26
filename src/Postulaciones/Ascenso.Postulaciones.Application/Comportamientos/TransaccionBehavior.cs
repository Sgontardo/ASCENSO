using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Comportamientos;

public sealed class TransaccionBehavior<TRequest, TResponse>(
    IUnidadDeTrabajo unidadDeTrabajo)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var esComando = typeof(TRequest).GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IComando<>));

        if (!esComando)
            return await next();

        var respuesta = await next();
        if (respuesta is Result r && r.EsFallido)
            return respuesta;

        await unidadDeTrabajo.GuardarCambiosAsync(cancellationToken);
        return respuesta;
    }
}
