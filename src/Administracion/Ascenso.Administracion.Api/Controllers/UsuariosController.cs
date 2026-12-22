using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Usuarios;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Usuarios internos y evaluadores externos (HU-75), con segundo factor y el permiso GestionarUsuarios (HU-77). Un usuario nunca se
/// borra: <c>DELETE</c> responde 405 e indica que solo se puede desactivar (CA-75.6).
/// </summary>
[ApiController]
[Route("api/identidad/usuarios")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
[Produces("application/json")]
public sealed class UsuariosController : ControllerBase
{
    private readonly ISender _sender;

    public UsuariosController(ISender sender) => _sender = sender;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UsuarioDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromQuery] EstadoDeUsuario? estado, [FromQuery] string? tipo, CancellationToken ct) =>
        (await _sender.Send(new ListarUsuarios(estado, tipo), ct)).ARespuesta();

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(UsuarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct) =>
        (await _sender.Send(new ObtenerUsuario(id), ct)).ARespuesta();

    /// <summary>
    /// Alta (CA-75.1): crea la cuenta en Keycloak con el rol del tipo y le envía la invitación para fijar su contraseña
    /// y su segundo factor. 422 si el correo ya es de otro usuario o de un postulante/becario (CA-75.2), si el tipo
    /// combina permisos incompatibles o si un evaluador externo no es solo del comité (FA-2).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(UsuarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Crear([FromBody] AltaDeUsuarioSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new CrearUsuarioInterno(s.Nombre, s.Correo, s.Tipo, s.Alcance, s.Programas, s.Externo, s.Institucion), ct)).ARespuesta();

    /// <summary>Cambio de tipo o alcance (FA-3). 422 <c>Usuarios.UltimaDireccion</c> si es la única Dirección activa.</summary>
    [HttpPut("{id:guid}/tipo-y-alcance")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CambiarTipoYAlcance(Guid id, [FromBody] TipoYAlcanceSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new CambiarTipoYAlcanceDeUsuario(id, s.Tipo, s.Alcance, s.Programas), ct)).ARespuesta();

    /// <summary>Desactivar con motivo (FA-4): deshabilita la cuenta y cierra sus sesiones.</summary>
    [HttpPost("{id:guid}/desactivar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Desactivar(Guid id, [FromBody] DesactivacionSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new DesactivarUsuario(id, s.Motivo), ct)).ARespuesta();

    /// <summary>
    /// Reactivar (FA-7). Si su tipo fue eliminado mientras estaba desactivado, el cuerpo indica otro <c>tipo</c>; sin él
    /// responde 422 <c>Usuarios.TipoDelUsuarioEliminado</c> (HU-76 FA-3).
    /// </summary>
    [HttpPost("{id:guid}/reactivar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reactivar(
        Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ReactivacionSolicitud? s,
        CancellationToken ct) =>
        (await _sender.Send(new ReactivarUsuario(id, s?.Tipo), ct)).ARespuesta();

    [HttpPost("{id:guid}/restablecer-segundo-factor")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RestablecerSegundoFactor(Guid id, CancellationToken ct) =>
        (await _sender.Send(new RestablecerSegundoFactorDeUsuario(id), ct)).ARespuesta();

    /// <summary>No existe el borrado: solo desactivar (CA-75.6).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status405MethodNotAllowed)]
    public IActionResult Borrar(Guid id)
    {
        Response.Headers.Allow = "GET, POST, PUT";
        return new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status405MethodNotAllowed,
            Title = UsuariosErrors.SoloDesactivar.Codigo,
            Detail = UsuariosErrors.SoloDesactivar.Descripcion
        }) { StatusCode = StatusCodes.Status405MethodNotAllowed, ContentTypes = { "application/problem+json" } };
    }
}

/// <summary>
/// Servicio interno para los demás microservicios: permisos actuales (para la autorización de la HU-77) y contacto
/// (para Comunicaciones). Ruta técnica fuera de <c>/api</c>, como <c>/internos/eventos</c>: el gateway no la expone.
/// Anónima mientras el equipo no acuerde la autenticación entre servicios.
/// </summary>
[ApiController]
[Route("internos/usuarios")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]
[ApiExplorerSettings(IgnoreApi = true)]
[Produces("application/json")]
public sealed class UsuariosInternosController : ControllerBase
{
    private readonly ISender _sender;

    public UsuariosInternosController(ISender sender) => _sender = sender;

    [HttpGet("{id:guid}/permisos")]
    public async Task<IActionResult> Permisos(Guid id, CancellationToken ct) =>
        (await _sender.Send(new ConsultarPermisosDeUsuario(id), ct)).ARespuesta();

    [HttpGet("{id:guid}/contacto")]
    public async Task<IActionResult> Contacto(Guid id, CancellationToken ct) =>
        (await _sender.Send(new ConsultarContactoDeUsuario(id), ct)).ARespuesta();
}

public sealed record AltaDeUsuarioSolicitud(
    string? Nombre, string? Correo, string? Tipo, TipoDeAlcance Alcance, IReadOnlyList<Guid>? Programas, bool Externo, string? Institucion);

public sealed record TipoYAlcanceSolicitud(string? Tipo, TipoDeAlcance Alcance, IReadOnlyList<Guid>? Programas);

public sealed record DesactivacionSolicitud(string? Motivo);

public sealed record ReactivacionSolicitud(string? Tipo);
