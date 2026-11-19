using Becas.Domain.Programas;
using Becas.Domain.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Becas.Api.Common;

public static class ResultExtensions
{
    public static ActionResult ToProblemDetails(this Result result)
    {
        if (result.EsExito)
            throw new InvalidOperationException("No se puede convertir un resultado exitoso en ProblemDetails.");

        var error = result.Error;

        var statusCode = error.Codigo switch
        {
            "Programa.AccesoDenegado" => StatusCodes.Status403Forbidden,
            "Programa.NombreRepetido" => StatusCodes.Status409Conflict,
            "Validacion.Error" or "NombrePrograma.Vacio" or "NombrePrograma.DemasiadoCorto" or "NombrePrograma.DemasiadoLargo"
                => StatusCodes.Status400BadRequest,
            "Programa.NoEncontrado" => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = error.Codigo,
            Detail = error.Descripcion,
            Type = $"https://httpstatuses.com/{statusCode}"
        };

        return new ObjectResult(problemDetails)
        {
            StatusCode = statusCode
        };
    }
}
