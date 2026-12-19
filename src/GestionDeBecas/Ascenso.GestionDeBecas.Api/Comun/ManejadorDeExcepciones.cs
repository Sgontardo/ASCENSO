using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Comun;

/// <summary>Si un servicio externo no responde, devuelve 503 ProblemDetails en lugar de un 500 genérico.</summary>
public sealed class ManejadorDeExcepciones : IExceptionHandler
{
    private readonly ILogger<ManejadorDeExcepciones> _logger;

    public ManejadorDeExcepciones(ILogger<ManejadorDeExcepciones> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception excepcion, CancellationToken ct)
    {
        var noDisponible = excepcion is HttpRequestException
                           || (excepcion is TaskCanceledException && !ct.IsCancellationRequested);
        if (!noDisponible)
            return false;

        _logger.LogWarning(excepcion, "Un servicio del que depende Gestión de la Beca no respondió.");
        http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await http.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Servicio.NoDisponible",
                Detail = "No se pudo verificar la información con otro servicio. Intente de nuevo más tarde."
            },
            (JsonSerializerOptions?)null, "application/problem+json", ct);
        return true;
    }
}
