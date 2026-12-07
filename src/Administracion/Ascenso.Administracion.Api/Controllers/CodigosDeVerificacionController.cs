using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Application.Verificacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Verificacion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Código de verificación de operaciones sensibles, servicio a servicio para Desembolsos (HU-41 y HU-43), con el
/// contrato de su <c>ServicioOtpIdentidad</c>. Los errores responden <c>{codigo, mensaje, intentosRestantes}</c>
/// con un código estable (<c>Otp.Incorrecto</c>, <c>Otp.Vencido</c>, <c>Otp.IntentosAgotados</c>, <c>Otp.YaUsado</c>,
/// <c>Otp.NoSolicitado</c>). Sin token, como la consulta de conflictos: estas rutas no deben publicarse en el
/// gateway del portal, solo en la red interna.
/// </summary>
[ApiController]
[Route("api/identidad/otp")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class CodigosDeVerificacionController : ControllerBase
{
    private readonly ISender _sender;

    public CodigosDeVerificacionController(ISender sender) => _sender = sender;

    /// <summary>Emite un código para la persona, la operación y la huella de los datos, y se lo envía por correo.</summary>
    [HttpPost("emitir")]
    [ProducesResponseType(typeof(CodigoEmitidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Emitir([FromBody] SolicitudDeEmision solicitud, CancellationToken ct)
    {
        var resultado = await _sender.Send(
            new EmitirCodigoDeVerificacion(solicitud.ActorId, solicitud.Operacion, solicitud.Huella), ct);
        return resultado.EsExito ? Ok(resultado.Valor) : Error(resultado.Error);
    }

    /// <summary>Valida el código. 200 <c>{validadoEn}</c>; si no coincide, 422 con el código y los intentos que quedan.</summary>
    [HttpPost("validar")]
    [ProducesResponseType(typeof(CodigoValidadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Validar([FromBody] SolicitudDeValidacion solicitud, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ValidarCodigoDeVerificacion(
            solicitud.ActorId, solicitud.Operacion, solicitud.Huella, solicitud.Codigo), ct);
        if (resultado.EsFallo)
            return Error(resultado.Error);

        var verificacion = resultado.Valor;
        return verificacion.EsValido
            ? Ok(new CodigoValidadoDto(verificacion.ValidadoEn!.Value))
            : UnprocessableEntity(new ErrorDeCodigo(verificacion.CodigoDeError!, Mensaje(verificacion), verificacion.IntentosRestantes));
    }

    private static ObjectResult Error(Error error)
    {
        var estado = error.Codigo == VerificacionErrors.CodigoDemasiadasSolicitudes
            ? StatusCodes.Status429TooManyRequests
            : ResultadoHttp.EstadoPara(error);
        return new ObjectResult(new ErrorDeCodigo(error.Codigo, error.Descripcion, null)) { StatusCode = estado };
    }

    private static string Mensaje(ResultadoDeVerificacion verificacion) => verificacion.CodigoDeError switch
    {
        VerificacionErrors.CodigoIncorrecto => $"El código es incorrecto. Le quedan {verificacion.IntentosRestantes} intento(s).",
        VerificacionErrors.CodigoVencido => "El código venció. Pida uno nuevo.",
        VerificacionErrors.CodigoIntentosAgotados => "Se agotaron los intentos. Pida un código nuevo.",
        VerificacionErrors.CodigoYaUsado => "El código ya fue usado.",
        _ => "No hay un código vigente para esta operación."
    };
}

public sealed record SolicitudDeEmision(Guid ActorId, string? Operacion, string? Huella);

public sealed record SolicitudDeValidacion(Guid ActorId, string? Operacion, string? Huella, string? Codigo);

public sealed record CodigoValidadoDto(DateTimeOffset ValidadoEn);

public sealed record ErrorDeCodigo(string Codigo, string Mensaje, int? IntentosRestantes);
