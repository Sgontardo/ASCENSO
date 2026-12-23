using Ascenso.Administracion.Api.Http;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application.Autorizacion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Api.Controllers;

/// <summary>
/// Permisos y alcance de la sesión (HU-77, nota de diseño): el portal oculta con ellos los botones que el usuario no
/// puede usar. Sin sesión válida responde 401 (FA-1) y, como todo el servicio, al personal sin segundo factor también
/// (CA-74.1). Cada operación sigue verificándose en el servidor.
/// </summary>
[ApiController]
[Route("api/identidad/mis-permisos")]
[Authorize]
[Produces("application/json")]
public sealed class MisPermisosController : ControllerBase
{
    private readonly ISender _sender;

    public MisPermisosController(ISender sender) => _sender = sender;

    [HttpGet]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]
    [ProducesResponseType(typeof(MisPermisosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Obtener(CancellationToken ct) =>
        (await _sender.Send(new ConsultarMisPermisos(), ct)).ARespuesta();
}
