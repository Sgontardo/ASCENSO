using System.Diagnostics;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Application.Comportamientos;

/// <summary>
/// Log técnico estructurado: correlación, actor, nombre del comando, duración y resultado.
/// Nunca registra el contenido del request (puede traer el número de cuenta).
/// </summary>
public sealed class RegistroTecnicoBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull, IRequest<TResponse>
    where TResponse : Result
{
    private readonly ILogger<RegistroTecnicoBehavior<TRequest, TResponse>> _logger;
    private readonly IUsuarioActual _usuario;

    public RegistroTecnicoBehavior(
        ILogger<RegistroTecnicoBehavior<TRequest, TResponse>> logger, IUsuarioActual usuario)
    {
        _logger = logger;
        _usuario = usuario;
    }

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var nombre = typeof(TRequest).Name;
        var correlacion = Activity.Current?.Id ?? Guid.NewGuid().ToString("N");
        var reloj = Stopwatch.StartNew();

        try
        {
            var respuesta = await next();
            reloj.Stop();

            _logger.LogInformation(
                "Comando {Comando} | correlación {Correlacion} | actor {Actor} ({Rol}) | {DuracionMs} ms | resultado {Resultado}",
                nombre, correlacion, _usuario.UsuarioId, _usuario.Rol, reloj.ElapsedMilliseconds,
                respuesta.EsExito ? "Exito" : respuesta.Error.Codigo);

            return respuesta;
        }
        catch (Exception ex)
        {
            reloj.Stop();
            _logger.LogError(ex,
                "Comando {Comando} | correlación {Correlacion} | actor {Actor} ({Rol}) | {DuracionMs} ms | resultado Excepcion",
                nombre, correlacion, _usuario.UsuarioId, _usuario.Rol, reloj.ElapsedMilliseconds);
            throw;
        }
    }
}
