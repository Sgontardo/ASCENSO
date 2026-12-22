using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.GestionDeBecas.Api.Comun;

/// <summary>Traduce <see cref="Result"/> y <see cref="Result{T}"/> a respuestas HTTP estándar (<see cref="ProblemDetails"/>).</summary>
public static class ResultadoHttp
{
    public static IActionResult De(Result resultado, object? cuerpoExito = null)
    {
        if (resultado.EsExito)
            return new OkObjectResult(cuerpoExito ?? new { procesado = true });

        return AProblemDetails(resultado.Error);
    }

    public static IActionResult De<T>(Result<T> resultado)
    {
        if (resultado.EsExito)
            return new OkObjectResult(resultado.Valor);

        return AProblemDetails(resultado.Error);
    }

    private static ObjectResult AProblemDetails(Error error)
    {
        var (status, titulo) = Clasificar(error);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = error.Mensaje,
        };
        problem.Extensions["codigo"] = error.Codigo;

        return new ObjectResult(problem) { StatusCode = status };
    }

    private static (int Status, string Titulo) Clasificar(Error error)
    {
        if (OtorgamientoErrors.EsFalloTransitorio(error))
            return (StatusCodes.Status503ServiceUnavailable, "Dependencia temporalmente no disponible");

        return error.Codigo switch
        {
            "Otp.DemasiadasSolicitudes" => (429, "Demasiadas solicitudes"),
            "Transitorio.Autorizacion" or "Otp.ServicioNoDisponible" or "Periodo.NoDisponible" => (503, "Dependencia no disponible"),
            var codigo when codigo.StartsWith("Otp.", StringComparison.Ordinal) => (422, "Verificación rechazada"),
            "Seguimiento.Dependencia" => (503, "Dependencia no disponible"),
            "Seguimiento.Evaluado" => (422, "Reporte evaluado"),
            "General.NoEncontrado" => (StatusCodes.Status404NotFound, "Recurso no encontrado"),
            "General.AccesoDenegado" => (StatusCodes.Status403Forbidden, "Acceso denegado"),
            "Concurrencia.Conflicto" => (StatusCodes.Status409Conflict, "Conflicto de estado"),
            _ => (StatusCodes.Status400BadRequest, "Solicitud inválida"),
        };
    }
}
