using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Application.Comportamientos;

public sealed class RegistroTecnicoBehavior<TRequest, TResponse>(
    ILogger<RegistroTecnicoBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var nombre = typeof(TRequest).Name;
        var sw = Stopwatch.StartNew();
        logger.LogInformation("Ejecutando {Solicitud}", nombre);
        try
        {
            var respuesta = await next();
            sw.Stop();
            logger.LogInformation("Completado {Solicitud} en {Ms} ms", nombre, sw.ElapsedMilliseconds);
            return respuesta;
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogError(ex, "Error en {Solicitud} tras {Ms} ms", nombre, sw.ElapsedMilliseconds);
            throw;
        }
    }
}
