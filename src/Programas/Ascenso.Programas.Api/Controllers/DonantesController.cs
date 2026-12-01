using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Domain.Donantes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// HU-29: registro y mantenimiento de donantes (design decisión 8). Solo mapea HTTP ↔ MediatR.
/// Administrador Financiero o Dirección con 2FA (CA-29.6, RN-12); la API vuelve a verificarlo en AutorizacionBehavior.
/// </summary>
[ApiController]
[Route("api/programas/donantes")]
[Produces("application/json")]
[Authorize(Policy = "RequiereFinanzasODireccion2FA")]
public class DonantesController : ControllerBase
{
    private readonly ISender _sender;

    public DonantesController(ISender sender) => _sender = sender;

    /// <summary>Registra un donante Activo. 409 con el id existente si la identificación ya está registrada (CA-29.1).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(DonanteDetalleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DonanteDetalleDto>> Registrar([FromBody] RegistrarDonanteRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(
            new RegistrarDonanteCommand(request.Nombre ?? string.Empty, request.Tipo, request.Identificacion ?? string.Empty, request.Contacto!), ct);

        return resultado.EsFallo
            ? resultado.ToProblemDetails()
            : CreatedAtAction(nameof(Obtener), new { id = resultado.Valor.Id }, resultado.Valor);
    }

    /// <summary>Busca donantes por nombre o identificación; la identificación se devuelve enmascarada.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DonanteResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<DonanteResumenDto>>> Buscar([FromQuery] string? buscar, CancellationToken ct)
    {
        var resultado = await _sender.Send(new BuscarDonantesQuery(buscar), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Detalle del donante con su identificación y contacto completos.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DonanteDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DonanteDetalleDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerDonanteQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Actualiza el contacto (FA-6). La identificación no se modifica.</summary>
    [HttpPut("{id:guid}/contacto")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActualizarContacto(Guid id, [FromBody] ContactoDto contacto, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ActualizarContactoDelDonanteCommand(id, contacto), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    /// <summary>Desactiva el donante (FA-5): conserva su historial y no admite aportes nuevos.</summary>
    [HttpPost("{id:guid}/desactivacion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Desactivar(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new DesactivarDonanteCommand(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }
}

/// <summary>Cuerpo de <c>POST api/programas/donantes</c>.</summary>
public sealed record RegistrarDonanteRequest(string? Nombre, TipoDeDonante Tipo, string? Identificacion, ContactoDto? Contacto);
