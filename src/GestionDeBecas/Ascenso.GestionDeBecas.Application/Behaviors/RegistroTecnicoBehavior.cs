using System.Diagnostics;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.GestionDeBecas.Application.Behaviors;

/// <summary>Registra el inicio, duración y resultado técnico de cada comando o consulta sin exponer datos sensibles.</summary>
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
        var cronometro = Stopwatch.StartNew();

        try
        {
            var respuesta = await next();
            cronometro.Stop();

            if (respuesta is Result { EsFallo: true } fallo)
            {
                logger.LogWarning(
                    "Solicitud {Solicitud} finalizó con error de negocio {Codigo} en {DuracionMs} ms",
                    nombre,
                    fallo.Error.Codigo,
                    cronometro.ElapsedMilliseconds);
            }
            else
            {
                logger.LogInformation(
                    "Solicitud {Solicitud} completada en {DuracionMs} ms",
                    nombre,
                    cronometro.ElapsedMilliseconds);
            }

            return respuesta;
        }
        catch (Exception ex)
        {
            cronometro.Stop();
            logger.LogError(
                ex,
                "Excepción no controlada ejecutando {Solicitud} tras {DuracionMs} ms",
                nombre,
                cronometro.ElapsedMilliseconds);
            throw;
        }
    }
}
