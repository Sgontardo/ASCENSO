using Ascenso.Evaluacion.Api.Http;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Application.ListasDeEspera.Consultas;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

/// <summary>
/// Consulta de la lista de espera del ciclo por el Coordinador responsable del programa (HU-24 FA-4, RF-10,
/// RF-37, RD-107). Exige JWT de Coordinador con verificación en dos pasos; el alcance por programa se valida en
/// el servidor y un programa ajeno responde 404 sin exponer entradas.
/// </summary>
[ApiController]
[Route("api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/lista-de-espera")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class ListaDeEsperaController : ControllerBase
{
    private readonly ISender _sender;

    public ListaDeEsperaController(ISender sender) => _sender = sender;

    /// <summary>
    /// Devuelve la fecha de vigencia, si la lista está vigente, vencida o cerrada, y cada entrada pendiente con
    /// posición, postulante, puntaje consolidado, monto estimado y estado; las entradas ya llamadas se exponen
    /// aparte para trazabilidad (CA-24.6, FA-4, RD-104). 404 si el ciclo no tiene lista conformada o es de otro
    /// programa.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ListaDeEsperaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(Guid programaId, Guid cicloId, CancellationToken ct) =>
        (await _sender.Send(new ObtenerListaDeEspera(programaId, cicloId), ct)).ARespuesta();
}
