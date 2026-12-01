using Ascenso.Postulaciones.Domain.Comun;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Http;

public static class ResultadoHttp
{
    public static IActionResult AActionResult<T>(Result<T> resultado, Func<T, IActionResult>? enExito = null)
    {
        if (resultado.EsExitoso)
            return enExito is not null ? enExito(resultado.Valor) : new OkObjectResult(resultado.Valor);

        return MapearError(resultado.Error);
    }

    public static IActionResult MapearError(Error error)
    {
        var statusCode = error.Tipo switch
        {
            TipoDeError.Validacion => StatusCodes.Status400BadRequest,
            TipoDeError.NoAutorizado => StatusCodes.Status401Unauthorized,
            TipoDeError.Prohibido => StatusCodes.Status403Forbidden,
            TipoDeError.NoEncontrado => StatusCodes.Status404NotFound,
            TipoDeError.Conflicto => StatusCodes.Status409Conflict,
            TipoDeError.ReglaDeNegocio => StatusCodes.Status422UnprocessableEntity,
            TipoDeError.ServicioNoDisponible => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        var payload = new
        {
            codigo = error.Codigo,
            mensaje = error.Mensaje,
            errores = error.Detalles
        };

        return new ObjectResult(payload) { StatusCode = statusCode };
    }
}
