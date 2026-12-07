using Ascenso.Reporteria.Domain.Comun;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Http;

/// <summary>
/// Traduce un <see cref="Result"/> a una respuesta HTTP, con la misma convención del Área 2:
/// *.AccesoDenegado → 403 · *NoEncontrado → 404 · *Vencido → 410 · Concurrencia.* → 409 · Validacion.* → 400 · Integracion.* → 503 · resto → 422.
/// Los errores viajan como ProblemDetails, con el código estable en "title" y el mensaje en "detail".
/// </summary>
public static class ResultadoHttp
{
    public static IActionResult ARespuesta<T>(this Result<T> resultado) =>
        resultado.EsExito ? new OkObjectResult(resultado.Valor) : Problema(resultado.Error);

    public static IActionResult ARespuesta(this Result resultado) =>
        resultado.EsExito ? new NoContentResult() : Problema(resultado.Error);

    public static int EstadoPara(Error error) => error.Codigo switch
    {
        var c when c.EndsWith("AccesoDenegado", StringComparison.Ordinal) => StatusCodes.Status403Forbidden,
        var c when c.EndsWith("NoEncontrado", StringComparison.Ordinal) => StatusCodes.Status404NotFound,
        var c when c.EndsWith("Vencido", StringComparison.Ordinal) => StatusCodes.Status410Gone,
        var c when c.StartsWith("Concurrencia.", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
        var c when c.StartsWith("Validacion.", StringComparison.Ordinal) => StatusCodes.Status400BadRequest,
        var c when c.StartsWith("Integracion.", StringComparison.Ordinal) => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status422UnprocessableEntity
    };

    public static ObjectResult Problema(Error error)
    {
        var estado = EstadoPara(error);
        return new ObjectResult(new ProblemDetails { Status = estado, Title = error.Codigo, Detail = error.Descripcion })
        {
            StatusCode = estado,
            ContentTypes = { "application/problem+json" }
        };
    }
}
