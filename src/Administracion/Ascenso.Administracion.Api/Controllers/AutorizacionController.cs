using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Domain.Autorizacion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Servicio abierto de autorización para los demás microservicios (HU-77; docs/ddd/area-7/09 §4). Ruta técnica fuera de
/// <c>/api</c>, como <c>/internos/eventos</c>: el gateway no la expone. Anónima mientras el equipo no acuerde la
/// autenticación entre servicios.
/// <list type="bullet">
/// <item><c>GET contexto/{usuarioId}?roles=Becario</c>: permisos, alcance, conflictos y alternos para decidir en su lado
/// (con una caché de pocos segundos).</item>
/// <item><c>POST decidir</c>: decide aquí y, si deniega algo sensible, registra <c>AccesoDenegado</c>.</item>
/// <item><c>POST accesos-denegados</c>: el servicio que decidió en su lado informa la denegación.</item>
/// </list>
/// </summary>
[ApiController]
[Route("internos/autorizacion")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]
[ApiExplorerSettings(IgnoreApi = true)]
[Produces("application/json")]
public sealed class AutorizacionController : ControllerBase
{
    private readonly ISender _sender;

    public AutorizacionController(ISender sender) => _sender = sender;

    [HttpGet("contexto/{usuarioId:guid}")]
    public async Task<IActionResult> Contexto(Guid usuarioId, [FromQuery] string[]? roles, CancellationToken ct) =>
        (await _sender.Send(new ConsultarContextoDeAutorizacion(usuarioId, roles), ct)).ARespuesta();

    [HttpPost("decidir")]
    public async Task<IActionResult> Decidir([FromBody] DecidirSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new AutorizarOperacion(s.UsuarioId, s.Roles, s.SegundoFactor, s.Permiso, s.ProgramaId, s.PersonaId,
            s.PropietarioId, s.Sensible, s.Servicio), ct)).ARespuesta();

    [HttpPost("accesos-denegados")]
    public async Task<IActionResult> AccesoDenegado([FromBody] AccesoDenegadoSolicitud s, CancellationToken ct) =>
        (await _sender.Send(new RegistrarAccesoDenegado(s.UsuarioId, s.Operacion, s.Motivo, s.Servicio, s.ProgramaId, s.RecursoId), ct))
        .ARespuesta();
}

public sealed record DecidirSolicitud(
    Guid UsuarioId, string[]? Roles, bool SegundoFactor, string? Permiso, Guid? ProgramaId, Guid? PersonaId, Guid? PropietarioId,
    bool Sensible, string? Servicio);

public sealed record AccesoDenegadoSolicitud(
    Guid UsuarioId, string? Operacion, MotivoDeDenegacion Motivo, string? Servicio, Guid? ProgramaId, Guid? RecursoId);
