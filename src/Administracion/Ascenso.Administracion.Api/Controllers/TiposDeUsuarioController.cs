using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application.Usuarios;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Tipos de usuario y sus permisos (HU-76), con segundo factor y el permiso GestionarTiposDeUsuario (HU-77). Cada tipo toma sus permisos de
/// una lista fija de operaciones (<c>GET api/identidad/permisos</c>). Un cambio de permisos rige para todos los
/// usuarios del tipo desde su siguiente operación (CA-76.1).
/// </summary>
[ApiController]
[Route("api/identidad")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
[Produces("application/json")]
public sealed class TiposDeUsuarioController : ControllerBase
{
    private readonly ISender _sender;

    public TiposDeUsuarioController(ISender sender) => _sender = sender;

    /// <summary>La lista fija de operaciones y los pares de permisos que no pueden ir juntos (RD-24).</summary>
    [HttpGet("permisos")]
    [ProducesResponseType(typeof(CatalogoDePermisosDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Permisos(CancellationToken ct) =>
        (await _sender.Send(new ConsultarCatalogoDePermisos(), ct)).ARespuesta();

    /// <summary>Tipos vigentes con sus permisos y cuántos usuarios activos tiene cada uno (paso 1).</summary>
    [HttpGet("tipos-de-usuario")]
    [ProducesResponseType(typeof(IReadOnlyList<TipoDeUsuarioDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar(CancellationToken ct) =>
        (await _sender.Send(new ListarTiposDeUsuario(), ct)).ARespuesta();

    [HttpGet("tipos-de-usuario/{codigo}")]
    [ProducesResponseType(typeof(TipoDeUsuarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(string codigo, CancellationToken ct) =>
        (await _sender.Send(new ObtenerTipoDeUsuario(codigo), ct)).ARespuesta();

    /// <summary>
    /// Tipo nuevo (FA-2). Su código sale del nombre ("Asistente de programa" → <c>AsistenteDePrograma</c>) y es el que
    /// se usa al asignarlo. 422 si el nombre ya existe o si combina permisos incompatibles (FA-1).
    /// </summary>
    [HttpPost("tipos-de-usuario")]
    [ProducesResponseType(typeof(TipoDeUsuarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Crear([FromBody] TipoDeUsuarioSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new CrearTipoDeUsuario(s.Nombre, s.Permisos), ct)).ARespuesta();

    /// <summary>
    /// Antes de confirmar (paso 4): cuántos usuarios activos se verán afectados y qué permisos se agregan y se quitan.
    /// Rechaza lo mismo que el cambio: choques (FA-1) y permisos protegidos de la Dirección (FA-4).
    /// </summary>
    [HttpPost("tipos-de-usuario/{codigo}/permisos/vista-previa")]
    [ProducesResponseType(typeof(VistaPreviaDePermisosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> VistaPrevia(string codigo, [FromBody] PermisosSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new PrevisualizarCambioDePermisos(codigo, s.Permisos), ct)).ARespuesta();

    /// <summary>Guarda el cambio ya confirmado y registra <c>PermisosDeTipoCambiados</c> con la lista anterior y la nueva (CA-76.5).</summary>
    [HttpPut("tipos-de-usuario/{codigo}/permisos")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CambiarPermisos(string codigo, [FromBody] PermisosSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new CambiarPermisosDeTipo(codigo, s.Permisos), ct)).ARespuesta();

    /// <summary>Elimina un tipo creado por la Dirección. 422 <c>TiposDeUsuario.TipoEnUso</c> si tiene usuarios activos (CA-76.3).</summary>
    [HttpDelete("tipos-de-usuario/{codigo}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Eliminar(string codigo, CancellationToken ct) =>
        (await _sender.Send(new EliminarTipoDeUsuario(codigo), ct)).ARespuesta();
}

public sealed record TipoDeUsuarioSolicitud(string? Nombre, IReadOnlyList<string>? Permisos);

public sealed record PermisosSolicitud(IReadOnlyList<string>? Permisos);
