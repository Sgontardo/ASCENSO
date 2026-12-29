using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
[Route("internos/otorgamiento/programas/{programaId:guid}/postulaciones/{postulacionId:guid}/preparacion")]
public sealed class PreparacionDeOtorgamientoController(ISender sender,
    IAlmacenDeDocumentos almacen, IGeneradorDeDocumentoDelCompromiso documentos, IConfiguration configuracion) : ControllerBase
{
    [HttpPost("~/internos/otorgamiento/programas/{programaId:guid}/preparacion-aceptacion")]
    public async Task<IActionResult> PrepararAceptacion(Guid programaId, DatosParaAceptar oferta, CancellationToken ct)
    {
        if (!CuentaAutorizada()) return NotFound();
        var r = await sender.Send(new PrepararAceptacionDeOferta(programaId, oferta.OfertaId,
            oferta.PostulanteId, oferta.PeriodoAcademicoId, oferta.CoberturaTotal), ct);
        return r.EsExito ? Ok(r.Valor) : Fallo(r.Error);
    }

    [HttpPost("~/internos/otorgamiento/programas/{programaId:guid}/validar-revision")]
    public async Task<IActionResult> ValidarRevision(Guid programaId, RevisionDeGestion revision, CancellationToken ct)
    {
        if (!CuentaAutorizada()) return NotFound();
        var r = await sender.Send(new ValidarRevisionDeGestion(programaId, revision.ActorId, revision.PostulanteId), ct);
        return r.EsExito ? NoContent() : Fallo(r.Error);
    }

    [HttpPut("~/internos/otorgamiento/becas/{becaId:guid}/compromisos/{archivoId:guid}")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<IActionResult> GuardarCompromiso(Guid becaId, Guid archivoId, ArchivoDeGestion archivo, CancellationToken ct)
    {
        if (!CuentaAutorizada()) return NotFound();
        if (archivo.Contenido is null || archivo.TipoMime is null) return BadRequest();
        var extension = ArchivoFirmado.ExtensionDe(archivo.TipoMime);
        var ruta = $"compromisos/gestion/{becaId}/{archivoId}.{extension}";
        if (ArchivoFirmado.Crear(ruta, archivo.TipoMime, archivo.Contenido.LongLength).EsFallo)
            return BadRequest();
        var guardado = await almacen.GuardarAsync(archivo.Contenido, ruta, archivo.TipoMime, ct);
        return Ok(new { guardado.Ruta });
    }

    [HttpPost("~/internos/otorgamiento/programas/{programaId:guid}/datos-compromiso")]
    public async Task<IActionResult> DatosCompromiso(Guid programaId, DatosDelTitular solicitud, CancellationToken ct)
    {
        if (!CuentaAutorizada()) return NotFound();
        var r = await sender.Send(new ConsultarTitularDeCompromiso(programaId, solicitud.PostulacionId, solicitud.PostulanteId), ct);
        return r.EsExito ? Ok(r.Valor) : Fallo(r.Error);
    }

    [HttpPost("~/internos/otorgamiento/compromisos/documento")]
    public IActionResult GenerarDocumento(DatosDelDocumentoDelCompromiso datos) =>
        CuentaAutorizada() ? File(documentos.Generar(datos), "application/pdf") : NotFound();

    [HttpPost("~/internos/otorgamiento/compromisos/archivo")]
    public async Task<IActionResult> LeerCompromiso(RutaDeCompromiso archivo, CancellationToken ct)
    {
        if (!CuentaAutorizada()) return NotFound();
        if (!archivo.Ruta.StartsWith("compromisos/", StringComparison.Ordinal)
            || archivo.Ruta.Contains("..", StringComparison.Ordinal) || archivo.Ruta.Contains('\\'))
            return BadRequest();
        var contenido = await almacen.LeerAsync(archivo.Ruta, ct);
        return contenido is null ? NotFound() : File(contenido, "application/octet-stream");
    }

    public sealed record DatosDelTitular(Guid PostulacionId, Guid PostulanteId);
    public sealed record RutaDeCompromiso(string Ruta);
    public sealed record RevisionDeGestion(Guid ActorId, Guid PostulanteId);
    public sealed record ArchivoDeGestion(byte[]? Contenido, string? TipoMime);
    [HttpPost]
    public async Task<IActionResult> Consultar(Guid programaId, Guid postulacionId, ActorDeEmision actor, CancellationToken ct)
    {
        if (!CuentaAutorizada())
            return NotFound();

        var r = await sender.Send(new PrepararEmision(programaId, postulacionId, actor.ActorId, actor.Rol), ct);
        return r.EsExito ? Ok(r.Valor) : Fallo(r.Error);
    }

    private IActionResult Fallo(Error error)
    {
        if (error == ProgramaErrors.AccesoDenegado) return Forbid();
        if (error == ErroresDePreparacion.NoEncontrado) return NotFound();
        if (error == ErroresDePreparacion.NoDisponible) return Conflict();
        return UnprocessableEntity(new { motivo = error.Codigo });
    }

    public sealed record ActorDeEmision(Guid ActorId, string Rol);
    public sealed record DatosParaAceptar(Guid OfertaId, Guid PostulanteId, Guid PeriodoAcademicoId, bool CoberturaTotal);

    private bool CuentaAutorizada() => configuracion["GESTION_BECAS_PRESUPUESTO_CLIENT_ID"] is { Length: > 0 } cliente
        && User.HasClaim("azp", cliente);
}
