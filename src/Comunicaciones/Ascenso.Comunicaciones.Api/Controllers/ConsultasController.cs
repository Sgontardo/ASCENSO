using Ascenso.Comunicaciones.Api.Http;
using Ascenso.Comunicaciones.Api.Seguridad;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Domain.Comun;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Comunicaciones.Api.Controllers;

/// <summary>
/// Consultas a la Fundación (HU-65) y su atención (HU-66). El solicitante es siempre el usuario del JWT: una consulta
/// ajena responde como no encontrada. Tras cada cambio se empuja el mensaje por <c>/hubs/consultas</c> (CA-65.2, CA-66.1).
/// </summary>
[ApiController]
[Route("api/comunicaciones/consultas")]
[Authorize]
[Produces("application/json")]
public sealed class ConsultasController : ControllerBase
{
    private readonly ISender _sender;

    public ConsultasController(ISender sender) => _sender = sender;

    /// <summary>Abre una consulta sobre una postulación o beca propia (multipart: el adjunto es opcional, PDF/PNG/JPG).</summary>
    [HttpPost]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaSolicitante)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ConsultaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Abrir([FromForm] FormularioDeConsulta formulario, CancellationToken ct)
    {
        var resultado = await _sender.Send(new AbrirConsulta(formulario.TipoDeExpediente, formulario.ExpedienteId, formulario.Asunto,
            formulario.Texto, formulario.IdCliente, await Archivo(formulario.Adjunto, ct)), ct);
        if (resultado.EsFallo) return ResultadoHttp.Problema(resultado.Error);
        await Avisar(resultado.Valor.Id, resultado.Valor.Mensajes.LastOrDefault()?.Id, ct);
        return CreatedAtAction(nameof(Obtener), new { id = resultado.Valor.Id }, resultado.Valor);
    }

    /// <summary>Mis consultas, la más reciente primero.</summary>
    [HttpGet("mias")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaSolicitante)]
    [ProducesResponseType(typeof(IReadOnlyList<ResumenDeConsultaDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Mias(CancellationToken ct) => (await _sender.Send(new MisConsultas(), ct)).ARespuesta();

    /// <summary>Bandeja del personal: solo su alcance, Abiertas primero y las más antiguas arriba (HU-66).</summary>
    [HttpGet("bandeja")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
    [ProducesResponseType(typeof(IReadOnlyList<ResumenDeConsultaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Bandeja([FromQuery] string? estado, [FromQuery] Guid? programaId, CancellationToken ct) =>
        (await _sender.Send(new BandejaDeConsultas(estado, programaId), ct)).ARespuesta();

    /// <summary>El hilo completo, para el solicitante o para quien la atiende.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]
    [ProducesResponseType(typeof(ConsultaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct) =>
        (await _sender.Send(new ObtenerConsulta(id), ct)).ARespuesta();

    /// <summary>El solicitante escribe en su consulta; si estaba Respondida vuelve a Abierta.</summary>
    [HttpPost("{id:guid}/mensajes")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaSolicitante)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MensajeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Escribir(Guid id, [FromForm] FormularioDeMensaje formulario, CancellationToken ct) =>
        await ConAviso(id, await _sender.Send(new EscribirEnConsulta(id, formulario.Texto, formulario.IdCliente,
            await Archivo(formulario.Adjunto, ct)), ct), ct);

    /// <summary>Quien atiende la consulta responde; pasa a Respondida.</summary>
    [HttpPost("{id:guid}/respuestas")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MensajeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Responder(Guid id, [FromForm] FormularioDeMensaje formulario, CancellationToken ct) =>
        await ConAviso(id, await _sender.Send(new ResponderConsulta(id, formulario.Texto, formulario.IdCliente,
            await Archivo(formulario.Adjunto, ct)), ct), ct);

    /// <summary>Deriva la consulta al Administrador financiero (FA-3).</summary>
    [HttpPost("{id:guid}/derivacion")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]
    [ProducesResponseType(typeof(ConsultaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Derivar(Guid id, [FromBody] SolicitudDeDerivacion solicitud, CancellationToken ct) =>
        await ConAviso(id, await _sender.Send(new DerivarConsulta(id, solicitud.Rol), ct), ct);

    /// <summary>Cierra la consulta (el solicitante o quien la atiende). Cerrada no admite más mensajes.</summary>
    [HttpPost("{id:guid}/cierre")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]
    [ProducesResponseType(typeof(ConsultaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cerrar(Guid id, CancellationToken ct) =>
        await ConAviso(id, await _sender.Send(new CerrarConsulta(id), ct), ct);

    /// <summary>Descarga el adjunto de un mensaje de la consulta.</summary>
    [HttpGet("{id:guid}/mensajes/{mensajeId:guid}/adjunto")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]
    [Produces("application/pdf", "image/png", "image/jpeg", "application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Adjunto(Guid id, Guid mensajeId, CancellationToken ct)
    {
        var archivo = await _sender.Send(new DescargarAdjuntoDeConsulta(id, mensajeId), ct);
        return archivo.EsFallo
            ? ResultadoHttp.Problema(archivo.Error)
            : File(archivo.Valor.Contenido, archivo.Valor.TipoDeContenido, archivo.Valor.Nombre);
    }

    // El aviso en tiempo real va después del commit del comando: el despacho del outbox es por minuto y el chat no puede esperar.
    private async Task<IActionResult> ConAviso(Guid id, Result<MensajeDto> resultado, CancellationToken ct)
    {
        if (resultado.EsExito) await Avisar(id, resultado.Valor.Id, ct);
        return resultado.ARespuesta();
    }

    private async Task<IActionResult> ConAviso(Guid id, Result<ConsultaDto> resultado, CancellationToken ct)
    {
        if (resultado.EsExito) await Avisar(id, null, ct);
        return resultado.ARespuesta();
    }

    private Task Avisar(Guid id, Guid? mensajeId, CancellationToken ct) => _sender.Send(new AvisarCambioDeConsulta(id, mensajeId), ct);

    private static async Task<ArchivoSubido?> Archivo(IFormFile? archivo, CancellationToken ct)
    {
        if (archivo is null || archivo.Length == 0) return null;
        using var memoria = new MemoryStream();
        await archivo.CopyToAsync(memoria, ct);
        return new ArchivoSubido(Path.GetFileName(archivo.FileName), memoria.ToArray());
    }
}

/// <summary>Formulario para abrir una consulta. <c>tipoDeExpediente</c>: Postulacion o Beca.</summary>
public sealed class FormularioDeConsulta
{
    public string? TipoDeExpediente { get; init; }
    public Guid ExpedienteId { get; init; }
    public string? Asunto { get; init; }
    public string? Texto { get; init; }

    /// <summary>Id que genera el portal para reintentar sin duplicar (FA-4).</summary>
    public Guid? IdCliente { get; init; }

    public IFormFile? Adjunto { get; init; }
}

public sealed class FormularioDeMensaje
{
    public string? Texto { get; init; }
    public Guid? IdCliente { get; init; }
    public IFormFile? Adjunto { get; init; }
}

public sealed record SolicitudDeDerivacion(string? Rol);
