using System.Text.Json;
using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

/// <summary>
/// HU-30: universidades aliadas y sus convenios (design decisión 9). Solo mapea HTTP ↔ MediatR. La escritura exige
/// Dirección con 2FA (RN-12); la API vuelve a verificarlo en AutorizacionBehavior.
/// </summary>
[ApiController]
[Route("api/programas/universidades")]
[Produces("application/json")]
public class UniversidadesAliadasController : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ISender _sender;

    public UniversidadesAliadasController(ISender sender) => _sender = sender;

    /// <summary>
    /// Registra la universidad con su convenio (CA-30.1). Multipart: <c>datos</c> (JSON) y <c>documento</c> (PDF del
    /// convenio, CA-30.5). 409 con el id existente si el RIF ya está registrado (CA-30.2).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ReferenciaDeArchivo.TamanoMaximo + 1_000_000)]
    [ProducesResponseType(typeof(UniversidadDetalleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UniversidadDetalleDto>> Registrar([FromForm] string datos, IFormFile? documento, CancellationToken ct)
    {
        var request = Deserializar<RegistrarUniversidadRequest>(datos);
        if (request is null || documento is null)
            return DatosInvalidos("Envíe el campo 'datos' en JSON y el PDF del convenio en 'documento'.");

        var resultado = await _sender.Send(new RegistrarUniversidadAliadaCommand(
            request.Nombre ?? string.Empty,
            request.Identificacion ?? string.Empty,
            request.Convenio!,
            await LeerAsync(documento, ct),
            request.Carreras ?? [],
            request.Contacto!,
            request.DatosBancarios!,
            request.Integracion), ct);

        return resultado.EsFallo
            ? resultado.ToProblemDetails()
            : CreatedAtAction(nameof(Obtener), new { id = resultado.Valor.Id }, resultado.Valor);
    }

    /// <summary>Busca universidades por nombre o RIF.</summary>
    [HttpGet]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioInterno)]
    [ProducesResponseType(typeof(IReadOnlyList<UniversidadResumenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UniversidadResumenDto>>> Buscar([FromQuery] string? buscar, CancellationToken ct)
    {
        var resultado = await _sender.Send(new BuscarUniversidadesAliadasQuery(buscar), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Detalle con convenios, carreras y costos; la cuenta bancaria va enmascarada.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaConveniosParaIntegracion)]
    [ProducesResponseType(typeof(UniversidadDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UniversidadDetalleDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ObtenerUniversidadAliadaQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Renueva el convenio (FA-3). Multipart: <c>datos</c> (resumen y fechas) y <c>documento</c> (PDF).</summary>
    [HttpPost("{id:guid}/convenios")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ReferenciaDeArchivo.TamanoMaximo + 1_000_000)]
    [ProducesResponseType(typeof(UniversidadDetalleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UniversidadDetalleDto>> Renovar(Guid id, [FromForm] string datos, IFormFile? documento, CancellationToken ct)
    {
        var convenio = Deserializar<ConvenioDto>(datos);
        if (convenio is null || documento is null)
            return DatosInvalidos("Envíe el campo 'datos' con el resumen y las fechas, y el PDF del convenio en 'documento'.");

        var resultado = await _sender.Send(new RenovarConvenioCommand(id, convenio, await LeerAsync(documento, ct)), ct);
        return resultado.EsFallo
            ? resultado.ToProblemDetails()
            : CreatedAtAction(nameof(Obtener), new { id }, resultado.Valor);
    }

    /// <summary>Agrega una carrera con su costo de referencia (FA-4).</summary>
    [HttpPost("{id:guid}/carreras")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(typeof(UniversidadDetalleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UniversidadDetalleDto>> AgregarCarrera(Guid id, [FromBody] CarreraConCostoDto carrera, CancellationToken ct)
    {
        var resultado = await _sender.Send(new AgregarCarreraAlConvenioCommand(id, carrera), ct);
        return resultado.EsFallo
            ? resultado.ToProblemDetails()
            : CreatedAtAction(nameof(Obtener), new { id }, resultado.Valor);
    }

    /// <summary>Retira una carrera: no recibe nuevas postulaciones; las becas vigentes no cambian (FA-4).</summary>
    [HttpPost("{id:guid}/carreras/{carreraId:guid}/retiro")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RetirarCarrera(Guid id, Guid carreraId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new RetirarCarreraDelConvenioCommand(id, carreraId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    /// <summary>HU-30: PDF del convenio vigente o histórico.</summary>
    [HttpGet("{id:guid}/convenios/{convenioId:guid}/documento")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioInterno)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DocumentoDelConvenio(Guid id, Guid convenioId, CancellationToken ct)
    {
        var resultado = await _sender.Send(new DocumentoDeConvenioQuery(id, convenioId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : File(resultado.Valor, "application/pdf", $"convenio-{convenioId}.pdf");
    }

    /// <summary>HU-31 (CA-31.2): historial de costos por carrera y periodo, con sus correcciones.</summary>
    [HttpGet("{id:guid}/costos")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioInterno)]
    [ProducesResponseType(typeof(IReadOnlyList<HistorialDeCostosDeCarreraDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<HistorialDeCostosDeCarreraDto>>> HistorialDeCostos(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new HistorialDeCostosQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>HU-31 (CA-31.1, FA-2): costos de matrícula de un periodo nuevo, todo o nada.</summary>
    [HttpPost("{id:guid}/costos")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarCostos(Guid id, [FromBody] RegistrarCostosRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new RegistrarCostosDeMatriculaCommand(id, request.PeriodoAcademicoId, request.Costos), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : CreatedAtAction(nameof(HistorialDeCostos), new { id }, null);
    }

    /// <summary>HU-31 (FA-1, CA-31.4): corrige un costo que no se usó en ningún cálculo, con justificación.</summary>
    [HttpPut("{id:guid}/costos/{carreraId:guid}/{periodoId:guid}")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CorregirCosto(Guid id, Guid carreraId, Guid periodoId, [FromBody] CorregirCostoRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new CorregirCostoDeMatriculaCommand(id, carreraId, periodoId, request.Monto, request.Justificacion), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    /// <summary>Paso 1 del cambio de datos bancarios: envía el código de un solo uso para estos datos (RN-11).</summary>
    [HttpPost("{id:guid}/datos-bancarios/solicitud")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(typeof(EmisionDeOtp), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmisionDeOtp>> SolicitarCambioDeDatosBancarios(Guid id, [FromBody] DatosBancariosDto datos, CancellationToken ct)
    {
        var resultado = await _sender.Send(new SolicitarCambioDeDatosBancariosCommand(id, datos), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Accepted(resultado.Valor);
    }

    /// <summary>Paso 2: confirma el cambio con el código recibido (mismos datos que en la solicitud).</summary>
    [HttpPut("{id:guid}/datos-bancarios")]
    [Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmarCambioDeDatosBancarios(Guid id, [FromBody] ConfirmarDatosBancariosRequest request, CancellationToken ct)
    {
        var resultado = await _sender.Send(new ConfirmarCambioDeDatosBancariosCommand(id, request.DatosBancarios!, request.Codigo ?? string.Empty), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : NoContent();
    }

    private static T? Deserializar<T>(string? json) where T : class
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<DocumentoDto> LeerAsync(IFormFile archivo, CancellationToken ct)
    {
        using var memoria = new MemoryStream();
        await archivo.CopyToAsync(memoria, ct);
        return new DocumentoDto(memoria.ToArray(), archivo.FileName, archivo.ContentType);
    }

    private static ActionResult DatosInvalidos(string detalle)
        => Result.Failure(new Error("Validacion.Error", detalle)).ToProblemDetails();
}

/// <summary>Contenido del campo <c>datos</c> de <c>POST api/programas/universidades</c>.</summary>
public sealed record RegistrarUniversidadRequest(
    string? Nombre,
    string? Identificacion,
    ConvenioDto? Convenio,
    IReadOnlyList<CarreraConCostoDto>? Carreras,
    ContactoDesignadoDto? Contacto,
    DatosBancariosDto? DatosBancarios,
    IntegracionAcademicaDto? Integracion);

/// <summary>Cuerpo de <c>PUT datos-bancarios</c>: los datos nuevos y el código de un solo uso.</summary>
public sealed record ConfirmarDatosBancariosRequest(DatosBancariosDto? DatosBancarios, string? Codigo);

/// <summary>
/// HU-30 (design decisión 7): convenios para el Área 1, con las respuestas que ya espera su <c>ConveniosHttpAdapter</c>.
/// Rol de servicio <c>Integracion</c>, o Dirección o Coordinador con 2FA.
/// </summary>
[ApiController]
[Route("api/programas/convenios")]
[Produces("application/json")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaConveniosParaIntegracion)]
public class ConveniosController : ControllerBase
{
    private readonly ISender _sender;

    public ConveniosController(ISender sender) => _sender = sender;

    /// <summary>Universidades disponibles hoy (convenio Vigente dentro de su vigencia).</summary>
    [HttpGet("universidades-vigentes")]
    [ProducesResponseType(typeof(IReadOnlyList<UniversidadConConvenioVigenteDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UniversidadConConvenioVigenteDto>>> UniversidadesVigentes(CancellationToken ct)
    {
        var resultado = await _sender.Send(new UniversidadesConConvenioVigenteQuery(), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    /// <summary>Carreras activas de una universidad disponible; 404 si no existe o su convenio venció.</summary>
    [HttpGet("universidades/{id:guid}/carreras")]
    [ProducesResponseType(typeof(IReadOnlyList<CarreraElegibleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<CarreraElegibleDto>>> Carreras(Guid id, CancellationToken ct)
    {
        var resultado = await _sender.Send(new CarrerasDeUniversidadQuery(id), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}

/// <summary>HU-31: cuerpo del registro de costos de un periodo.</summary>
public sealed record RegistrarCostosRequest(Guid PeriodoAcademicoId, IReadOnlyList<CostoDeCarreraDto> Costos);

/// <summary>HU-31 FA-1: cuerpo de la corrección de un costo.</summary>
public sealed record CorregirCostoRequest(decimal Monto, string Justificacion);
