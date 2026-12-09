using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Domain.Bitacora;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Bitácora de auditoría (HU-70). No existe edición ni borrado para ningún rol, incluida la Dirección: cualquier
/// PUT, PATCH o DELETE responde 405 y queda registrado como <c>IntentoDeAlteracionDeBitacora</c> con quien lo intentó
/// (CA-70.3, FA-2). La consulta (HU-71) exige verificación en dos pasos y muestra solo lo que el servicio de
/// autorización del Área 7 deja ver: la Dirección todo, un Coordinador sus programas.
/// </summary>
[ApiController]
[Route("api/reporteria/bitacora")]
[Authorize]
[Produces("application/json")]
public sealed class BitacoraController : ControllerBase
{
    private readonly ISender _mediador;

    public BitacoraController(ISender mediador) => _mediador = mediador;

    /// <summary>Busca por entidad, persona, actor, acción, programa y rango de fechas (días de la Fundación).</summary>
    [HttpGet]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
    [ProducesResponseType(typeof(PaginaDeBitacoraDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Buscar([FromQuery] FiltrosDeConsulta filtros, [FromQuery] int pagina = 1,
        [FromQuery] int tamano = 50, CancellationToken ct = default) =>
        (await _mediador.Send(new BuscarEnBitacora(filtros.AFiltros(), pagina, tamano), ct)).ARespuesta();

    /// <summary>Exporta el resultado de la búsqueda en CSV o PDF; la exportación queda en la bitácora.</summary>
    [HttpGet("exportar")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
    [Produces("text/csv", "application/pdf", "application/json")]
    public async Task<IActionResult> Exportar([FromQuery] FiltrosDeConsulta filtros, [FromQuery] string? formato = "csv",
        CancellationToken ct = default)
    {
        var archivo = await _mediador.Send(new ExportarBitacora(filtros.AFiltros(), formato), ct);
        return archivo.EsFallo
            ? ResultadoHttp.Problema(archivo.Error)
            : File(archivo.Valor.Contenido, archivo.Valor.TipoDeContenido, archivo.Valor.Nombre);
    }

    /// <summary>Detalle de un registro con sus datos completos.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
    [ProducesResponseType(typeof(RegistroDeBitacoraDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct) =>
        (await _mediador.Send(new ObtenerRegistroDeBitacora(id), ct)).ARespuesta();

    [AcceptVerbs("PUT", "PATCH", "DELETE")]
    [Route("")]
    [Route("{**resto}")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status405MethodNotAllowed)]
    public async Task<IActionResult> RechazarAlteracion(CancellationToken ct)
    {
        var registro = await _mediador.Send(new RegistrarIntentoDeAlteracion(Request.Method, Request.Path.Value ?? string.Empty), ct);
        if (registro.EsFallo)
            return registro.ARespuesta();

        Response.Headers.Allow = "GET";
        return new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status405MethodNotAllowed,
            Title = BitacoraErrors.Inmutable.Codigo,
            Detail = BitacoraErrors.Inmutable.Descripcion
        })
        {
            StatusCode = StatusCodes.Status405MethodNotAllowed,
            ContentTypes = { "application/problem+json" }
        };
    }
}

/// <summary>Filtros de la consulta tal como llegan en la URL.</summary>
public sealed record FiltrosDeConsulta
{
    public string? EntidadId { get; init; }
    public Guid? PersonaId { get; init; }
    public Guid? ActorId { get; init; }
    public string? Accion { get; init; }
    public Guid? ProgramaId { get; init; }
    public DateOnly? Desde { get; init; }
    public DateOnly? Hasta { get; init; }

    public FiltrosDeBitacora AFiltros() => new(EntidadId, PersonaId, ActorId, Accion, ProgramaId, Desde, Hasta);
}
