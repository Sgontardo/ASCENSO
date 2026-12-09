using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Application.Cuentas;
using Ascenso.Administracion.Domain.Cuentas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Cuentas de postulantes (HU-73). Sin token: la persona todavía no tiene cuenta o no puede entrar. El inicio de sesión
/// es el de Keycloak (Authorization Code con PKCE), que exige el correo verificado y bloquea tras 5 intentos fallidos.
/// Reenviar la verificación y recuperar la contraseña responden igual exista o no la cuenta, para no revelar correos.
/// </summary>
[ApiController]
[Route("api/identidad/cuentas")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class CuentasController : ControllerBase
{
    private const string RutaDeRecuperacion = "/api/identidad/cuentas/recuperacion";

    private readonly ISender _sender;

    public CuentasController(ISender sender) => _sender = sender;

    /// <summary>
    /// Crea la cuenta pendiente de verificación con el rol Postulante y envía el enlace de verificación (vence en 24 horas).
    /// Contraseña: al menos 10 caracteres, con letras y números. Si el correo ya tiene cuenta responde 422
    /// <c>Cuentas.CorreoNoDisponible</c> sin datos de esa cuenta y con <c>recuperarContrasena</c>.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(CuentaCreadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Crear([FromBody] SolicitudDeCuenta solicitud, CancellationToken ct)
    {
        var resultado = await _sender.Send(new CrearCuentaDePostulante(solicitud.Nombre, solicitud.Correo, solicitud.Contrasena,
            solicitud.AceptaTratamientoDeDatos), ct);
        if (resultado.EsExito) return StatusCode(StatusCodes.Status201Created, resultado.Valor);

        var problema = ResultadoHttp.Problema(resultado.Error);
        if (resultado.Error == CuentasErrors.CorreoNoDisponible && problema.Value is ProblemDetails detalles)
            detalles.Extensions["recuperarContrasena"] = RutaDeRecuperacion;
        return problema;
    }

    /// <summary>Reenvía el enlace de verificación si la cuenta existe y no está verificada (FA-3). Siempre 202.</summary>
    [HttpPost("verificacion/reenvio")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ReenviarVerificacion([FromBody] SolicitudPorCorreo solicitud, CancellationToken ct) =>
        Aceptada(await _sender.Send(new ReenviarVerificacionDeCorreo(solicitud.Correo), ct));

    /// <summary>Envía el enlace para definir una contraseña nueva si el correo tiene cuenta (FA-5). Siempre 202.</summary>
    [HttpPost("recuperacion")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Recuperar([FromBody] SolicitudPorCorreo solicitud, CancellationToken ct) =>
        Aceptada(await _sender.Send(new SolicitarRecuperacionDeContrasena(solicitud.Correo), ct));

    private static IActionResult Aceptada(Domain.Comun.Result resultado) =>
        resultado.EsExito
            ? new AcceptedResult((string?)null, new { mensaje = "Si el correo tiene una cuenta, le enviamos el enlace." })
            : ResultadoHttp.Problema(resultado.Error);
}

/// <summary>Formulario de "Crear cuenta".</summary>
public sealed record SolicitudDeCuenta(string? Nombre, string? Correo, string? Contrasena, bool AceptaTratamientoDeDatos);

public sealed record SolicitudPorCorreo(string? Correo);
