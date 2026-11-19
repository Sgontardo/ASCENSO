using System.Diagnostics;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.Evaluacion.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) de log técnico: una entrada estructurada por request, con id de correlación, actor,
/// nombre del request, duración y resultado. Es el primer behavior de la cadena (D-A2-01).
/// No reemplaza a la bitácora de negocio (D-A2-03).
/// </summary>
public sealed class RegistroTecnicoBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<RegistroTecnicoBehavior<TRequest, TResponse>> _logger;
    private readonly IUsuarioActual _usuario;
    private readonly ICorrelacion _correlacion;

    public RegistroTecnicoBehavior(
        ILogger<RegistroTecnicoBehavior<TRequest, TResponse>> logger, IUsuarioActual usuario, ICorrelacion correlacion)
    {
        _logger = logger;
        _usuario = usuario;
        _correlacion = correlacion;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var nombre = typeof(TRequest).Name;
        var cronometro = Stopwatch.StartNew();
        try
        {
            var respuesta = await next();
            var resultado = respuesta is Result { EsFallo: true } fallo ? fallo.Error.Codigo : "Exito";

            _logger.LogInformation(
                "[{Correlacion}] {Request} por {Actor} ({Rol}) terminó en {Resultado} ({Milisegundos} ms)",
                _correlacion.Id, nombre, _usuario.Id, _usuario.Rol, resultado, cronometro.ElapsedMilliseconds);

            return respuesta;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[{Correlacion}] {Request} por {Actor} ({Rol}) falló con una excepción ({Milisegundos} ms)",
                _correlacion.Id, nombre, _usuario.Id, _usuario.Rol, cronometro.ElapsedMilliseconds);
            throw;
        }
    }
}
