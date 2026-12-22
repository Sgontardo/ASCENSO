using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application.Verificacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Verificacion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Código de verificación de operaciones sensibles, servicio a servicio para Desembolsos y Gestión de Becas (HU-41 y
/// HU-43), con el contrato de su <c>ServicioOtpIdentidad</c>. Exige JWT M2M (<c>PoliticaServicioInterno</c>) y,
/// si <c>ADMINISTRACION_OTP_CLIENTES_PERMITIDOS</c> está configurada, que el <c>azp</c> esté en la lista. Los errores
/// responden <c>{codigo, mensaje, intentosRestantes}</c> con un código estable.
/// </summary>
[ApiController]
[Route("api/identidad/otp")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]
[Produces("application/json")]
public sealed class CodigosDeVerificacionController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IConfiguration _configuracion;

    public CodigosDeVerificacionController(ISender sender, IConfiguration configuracion)
    {
        _sender = sender;
        _configuracion = configuracion;
    }

    /// <summary>Emite un código para la persona, la operación y la huella de los datos, y se lo envía por correo.</summary>
    [HttpPost("emitir")]
    [ProducesResponseType(typeof(CodigoEmitidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorDeCodigo), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Emitir([FromBody] SolicitudDeEmision solicitud, CancellationToken ct)
    {
        if (ClienteNoAutorizado() is { } rechazo) return rechazo;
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
        if (ClienteNoAutorizado() is { } rechazo) return rechazo;
        var resultado = await _sender.Send(new ValidarCodigoDeVerificacion(
            solicitud.ActorId, solicitud.Operacion, solicitud.Huella, solicitud.Codigo), ct);
        if (resultado.EsFallo)
            return Error(resultado.Error);

        var verificacion = resultado.Valor;
        return verificacion.EsValido
            ? Ok(new CodigoValidadoDto(verificacion.ValidadoEn!.Value))
            : UnprocessableEntity(new ErrorDeCodigo(verificacion.CodigoDeError!, Mensaje(verificacion), verificacion.IntentosRestantes));
    }

    private IActionResult? ClienteNoAutorizado()
    {
        var permitidos = _configuracion["ADMINISTRACION_OTP_CLIENTES_PERMITIDOS"];
        if (string.IsNullOrWhiteSpace(permitidos)) return null;
        var azp = User.FindFirst("azp")?.Value;
        if (permitidos.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(cliente => string.Equals(cliente, azp, StringComparison.OrdinalIgnoreCase)))
            return null;

        return new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Acceso.ClienteNoAutorizado",
            Detail = "El cliente no está autorizado para operar códigos de verificación."
        })
        {
            StatusCode = StatusCodes.Status403Forbidden,
            ContentTypes = { "application/problem+json" }
        };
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
