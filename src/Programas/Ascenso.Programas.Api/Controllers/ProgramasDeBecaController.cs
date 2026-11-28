using System.Text.Json;
using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Application.Programas.CambiarCoordinador;
using Ascenso.Programas.Application.Programas.Modificar;
using Ascenso.Programas.Application.Programas.Registrar;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[Route("api/programas")]
[Route("api/programas-de-beca")]
[Produces("application/json")]
public class ProgramasDeBecaController : ControllerBase
{
    private readonly ISender _sender;

    public ProgramasDeBecaController(ISender sender)
    {
        _sender = sender;
    }

    /// <summary>
    /// Registra un nuevo programa de becas (HU-26, CA-26.1).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "RequiereDireccion2FA")]
    [ProducesResponseType(typeof(ProgramaRegistradoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ProgramaRegistradoDto>> Registrar(
        [FromBody] JsonElement rawBody,
        CancellationToken ct)
    {
        // 3.3.6 / CA-26.4: Rechazar si el cliente intenta fijar presupuestoTotal o estado
        if (rawBody.ValueKind == JsonValueKind.Object)
        {
            if (rawBody.TryGetProperty("presupuestoTotal", out _) || rawBody.TryGetProperty("PresupuestoTotal", out _))
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "CampoNoPermitido",
                    Detail = "El campo 'presupuestoTotal' es calculado exclusivamente por el servidor y no debe ser enviado (RD-09)."
                });
            }

            if (rawBody.TryGetProperty("estado", out _) || rawBody.TryGetProperty("Estado", out _))
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "CampoNoPermitido",
                    Detail = "El campo 'estado' es asignado por el servidor y no debe ser enviado en la solicitud."
                });
            }
        }

        var command = JsonSerializer.Deserialize<RegistrarProgramaCommand>(
            rawBody.GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (command == null)
            return BadRequest(new ProblemDetails { Title = "SolicitudInvalida", Detail = "El cuerpo de la solicitud no puede estar vacío." });

        var resultado = await _sender.Send(command, ct);

        if (resultado.EsFallo)
            return resultado.ToProblemDetails();

        return CreatedAtAction(
            nameof(Registrar),
            new { id = resultado.Valor.Id },
            resultado.Valor);
    }

    /// <summary>
    /// Modifica los datos de un programa de becas en estado EnConfiguracion (FA-5, FA-5b).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequiereDireccion2FA")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Modificar(
        [FromRoute] Guid id,
        [FromBody] ModificarProgramaRequest request,
        CancellationToken ct)
    {
        var command = new ModificarProgramaCommand(
            id,
            request.Nombre,
            request.Descripcion,
            request.Cobertura,
            request.Cupo,
            request.DuracionPeriodos,
            request.PermiteAcumulacion,
            request.ExigeCompromiso,
            request.Justificacion);

        var resultado = await _sender.Send(command, ct);

        if (resultado.EsFallo)
            return resultado.ToProblemDetails();

        return NoContent();
    }

    /// <summary>
    /// Cambia el Coordinador responsable del programa de becas (FA-6).
    /// </summary>
    [HttpPut("{id:guid}/coordinador")]
    [Authorize(Policy = "RequiereDireccion2FA")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CambiarCoordinador(
        [FromRoute] Guid id,
        [FromBody] CambiarCoordinadorRequest request,
        CancellationToken ct)
    {
        var command = new CambiarCoordinadorCommand(id, request.NuevoCoordinadorId, request.Justificacion);

        var resultado = await _sender.Send(command, ct);

        if (resultado.EsFallo)
            return resultado.ToProblemDetails();

        return NoContent();
    }
}

public sealed record ModificarProgramaRequest(
    string Nombre,
    string? Descripcion,
    CoberturaDto Cobertura,
    int Cupo,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool ExigeCompromiso,
    string Justificacion);

public sealed record CambiarCoordinadorRequest(
    Guid NuevoCoordinadorId,
    string Justificacion);
