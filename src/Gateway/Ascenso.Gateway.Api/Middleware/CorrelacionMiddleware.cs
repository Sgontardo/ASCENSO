using System.Diagnostics;

namespace Ascenso.Gateway.Api.Middleware;

/// <summary>
/// Propaga o genera X-Correlation-Id en request y response y registra un log estructurado
/// de la operación (sin Authorization, cookies ni cuerpos).
/// </summary>
public sealed class CorrelacionMiddleware
{
    public const string NombreCabecera = "X-Correlation-Id";

    private readonly RequestDelegate _siguiente;
    private readonly ILogger<CorrelacionMiddleware> _logger;

    public CorrelacionMiddleware(RequestDelegate siguiente, ILogger<CorrelacionMiddleware> logger)
    {
        _siguiente = siguiente;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext contexto)
    {
        var correlacionId = contexto.Request.Headers[NombreCabecera].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlacionId))
        {
            correlacionId = Guid.NewGuid().ToString("D");
        }

        contexto.Request.Headers[NombreCabecera] = correlacionId;
        contexto.Response.Headers[NombreCabecera] = correlacionId;
        contexto.Response.OnStarting(() =>
        {
            contexto.Response.Headers[NombreCabecera] = correlacionId;
            return Task.CompletedTask;
        });

        var cronometro = Stopwatch.StartNew();
        try
        {
            await _siguiente(contexto);
        }
        finally
        {
            cronometro.Stop();
            _logger.LogInformation(
                "Solicitud {Metodo} {Ruta} respondida {CodigoHttp} en {DuracionMs} ms (CorrelacionId: {CorrelacionId})",
                contexto.Request.Method,
                contexto.Request.Path.Value,
                contexto.Response.StatusCode,
                cronometro.ElapsedMilliseconds,
                correlacionId);
        }
    }
}
