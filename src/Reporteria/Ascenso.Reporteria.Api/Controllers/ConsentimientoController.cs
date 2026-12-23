using Ascenso.Reporteria.Api.Http;
using Ascenso.Reporteria.Api.Seguridad;
using Ascenso.Reporteria.Application.Consentimientos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Reporteria.Api.Controllers;

/// <summary>
/// Mi beca › Privacidad (HU-67): el becario ve los donantes de su programa, qué se compartiría y qué nunca, y otorga o
/// retira su consentimiento. Solo el propio becario; para cualquier otra persona, 403.
/// </summary>
[ApiController]
[Route("api/reporteria")]
[Authorize]
[Produces("application/json")]
public sealed class ConsentimientoController : ControllerBase
{
    private readonly ISender _mediador;

    public ConsentimientoController(ISender mediador) => _mediador = mediador;

    [HttpGet("mis-becas/privacidad")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
    [ProducesResponseType(typeof(IReadOnlyList<PrivacidadDeLaBecaDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MisBecas(CancellationToken ct) =>
        (await _mediador.Send(new VerMisConsentimientos(), ct)).ARespuesta();

    [HttpGet("becas/{becaId:guid}/consentimiento")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
    [ProducesResponseType(typeof(PrivacidadDeLaBecaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Ver(Guid becaId, CancellationToken ct) =>
        (await _mediador.Send(new VerMiConsentimiento(becaId), ct)).ARespuesta();

    /// <summary>Datos entre Nombre, Universidad, Carrera, Promedio y Testimonio (este último con su texto).</summary>
    [HttpPost("becas/{becaId:guid}/consentimiento/otorgamiento")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
    [ProducesResponseType(typeof(PrivacidadDeLaBecaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Otorgar(Guid becaId, [FromBody] OtorgamientoSolicitado cuerpo, CancellationToken ct) =>
        (await _mediador.Send(new OtorgarConsentimiento(becaId, cuerpo.Datos ?? Array.Empty<string>(), cuerpo.Testimonio), ct)).ARespuesta();

    [HttpPost("becas/{becaId:guid}/consentimiento/retiro")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]
    [ProducesResponseType(typeof(PrivacidadDeLaBecaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Retirar(Guid becaId, CancellationToken ct) =>
        (await _mediador.Send(new RetirarConsentimiento(becaId), ct)).ARespuesta();
}

public sealed record OtorgamientoSolicitado(string[]? Datos, string? Testimonio);
