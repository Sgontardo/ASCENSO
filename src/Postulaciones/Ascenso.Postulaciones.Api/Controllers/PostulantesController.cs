using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Postulantes.ActualizarPerfil;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Application.Postulantes.RegistrarPerfil;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
public sealed class PostulantesController(ISender sender) : ControllerBase
{
    [HttpGet("internos/personas/{personaId:guid}/nombre")]
    [Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> NombreInterno(Guid personaId, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ObtenerNombreInterno(personaId), ct));

    [HttpGet("internos/personas/{personaId:guid}/contacto")]
    [Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> ContactoInterno(Guid personaId, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ObtenerContactoInterno(personaId), ct));

    [HttpGet("internos/postulantes/buscar")]
    [Authorize(Policy = PoliticasDeAutorizacion.BusquedaDePostulantes)]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> BuscarPostulantes(
        [FromQuery] string? termino,
        [FromQuery] Guid? programaId,
        CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(
            new BuscarPostulantesParaConflictoQuery(termino, programaId, User.IsInRole("ServicioInterno")), ct));

    [HttpGet("postulantes/buscar")]
    [Authorize(Policy = PoliticasDeAutorizacion.PersonalConSegundoFactor)]
    public async Task<IActionResult> BuscarPostulantesPublico(
        [FromQuery] string? termino,
        [FromQuery] Guid? programaId,
        CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(
            new BuscarPostulantesParaConflictoQuery(termino, programaId, false), ct));

    [HttpGet("universidades")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    public async Task<IActionResult> ListarUniversidades(CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(new ListarUniversidadesQuery(), cancellationToken);
        return ResultadoHttp.AActionResult(resultado);
    }

    [HttpGet("universidades/{id:guid}/carreras")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    public async Task<IActionResult> ListarCarreras(Guid id, CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(new ListarCarrerasQuery(id), cancellationToken);
        return ResultadoHttp.AActionResult(resultado);
    }

    [HttpGet("perfil")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    public async Task<IActionResult> ObtenerMiPerfil(CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(new ObtenerMiPerfilQuery(), cancellationToken);
        return ResultadoHttp.AActionResult(resultado);
    }

    [HttpPost("perfil")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    public async Task<IActionResult> RegistrarPerfil(
        [FromBody] RegistrarPerfilCommand command,
        CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(command, cancellationToken);
        return ResultadoHttp.AActionResult(resultado, id => Created($"/perfil", new { id }));
    }

    [HttpPut("perfil")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    public async Task<IActionResult> ActualizarPerfil(
        [FromBody] ActualizarPerfilCommand command,
        CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(command, cancellationToken);
        return ResultadoHttp.AActionResult(resultado);
    }

    [HttpGet("postulantes/{id:guid}")]
    [Authorize(Policy = PoliticasDeAutorizacion.PersonalConSegundoFactor)]
    public async Task<IActionResult> ObtenerPerfilPostulante(Guid id, CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(new ObtenerPerfilPostulanteQuery(id), cancellationToken);
        return ResultadoHttp.AActionResult(resultado);
    }
}
