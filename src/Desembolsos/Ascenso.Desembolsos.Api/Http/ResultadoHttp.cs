using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Http;

public static class ResultadoHttp
{
    public static IActionResult ARespuesta<T>(this Result<T> resultado) =>
        resultado.EsExito ? new OkObjectResult(resultado.Valor) : Problema(resultado.Error);

    public static IActionResult ARespuestaAceptada<T>(this Result<T> resultado) =>
        resultado.EsExito ? new AcceptedResult((string?)null, resultado.Valor) : Problema(resultado.Error);

    public static int EstadoPara(Error error) => error.Codigo switch
    {
        var c when c.EndsWith("AccesoDenegado", StringComparison.Ordinal) => StatusCodes.Status403Forbidden,
        var c when c.EndsWith("NoEncontrado", StringComparison.Ordinal) => StatusCodes.Status404NotFound,
        var c when c.StartsWith("Concurrencia.", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
        "DatosDePago.YaRegistrados" => StatusCodes.Status409Conflict,
        "Calendario.YaProgramado" => StatusCodes.Status409Conflict,
        "Desembolso.YaProcesado" => StatusCodes.Status409Conflict,
        OtpErrors.CodigoDemasiadasSolicitudes => StatusCodes.Status429TooManyRequests,
        OtpErrors.CodigoServicioNoDisponible => StatusCodes.Status503ServiceUnavailable,
        "Calendario.EstadoDeBecaNoVerificable" => StatusCodes.Status503ServiceUnavailable,
        "Convenio.ServicioNoDisponible" => StatusCodes.Status503ServiceUnavailable,
        "Reporte.ServicioNoDisponible" => StatusCodes.Status503ServiceUnavailable,
        "Transitorio.Autorizacion" => StatusCodes.Status503ServiceUnavailable,
        var c when c.StartsWith("Validacion.", StringComparison.Ordinal) => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status422UnprocessableEntity
    };

    public static ObjectResult Problema(Error error)
    {
        var estado = EstadoPara(error);
        return new ObjectResult(new ProblemDetails { Status = estado, Title = error.Codigo, Detail = error.Mensaje })
        {
            StatusCode = estado,
            ContentTypes = { "application/problem+json" }
        };
    }
}
