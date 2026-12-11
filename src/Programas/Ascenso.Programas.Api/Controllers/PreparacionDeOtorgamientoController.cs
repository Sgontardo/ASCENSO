using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
[Route("internos/otorgamiento/programas/{programaId:guid}/postulaciones/{postulacionId:guid}/preparacion")]
public sealed class PreparacionDeOtorgamientoController(IPostulacionesSeleccionadasReader seleccionadas,
    IProgramaRepository programas, IBecasVigentesReader becas, IUniversidadAliadaRepository universidades,
    IBecarioRepository becarios, IConflictosDeInteres conflictos, IAlmacenDeDocumentos almacen, IGeneradorDeDocumentoDelCompromiso documentos, IConfiguration configuracion) : ControllerBase
{
    [HttpPost("~/internos/otorgamiento/programas/{programaId:guid}/preparacion-aceptacion")]
    public async Task<IActionResult> PrepararAceptacion(Guid programaId, DatosParaAceptar oferta, CancellationToken ct)
    {
        if (!CuentaAutorizada()) return NotFound();
        var programa = await programas.ObtenerPorIdAsync(programaId, ct);
        if (programa is null) return NotFound();
        var vigentes = await becas.DelPostulanteAsync(oferta.PostulanteId, oferta.OfertaId, ct);
        if (ServicioDeNoDobleBeneficio.Verificar(vigentes, oferta.CoberturaTotal, true, oferta.PeriodoAcademicoId).Impide)
            return UnprocessableEntity();

        var becario = await becarios.ObtenerPorPostulanteAsync(oferta.PostulanteId, ct);
        return Ok(new
        {
            becarioId = becario?.Id,
            programa.CoordinadorId,
            obligaciones = programa.Configuracion?.TextoDelCompromiso,
            diasParaEntregar = programa.Configuracion?.Plazos?.DiasParaEntregarCompromiso
        });
    }

    [HttpPost("~/internos/otorgamiento/programas/{programaId:guid}/validar-revision")]
    public async Task<IActionResult> ValidarRevision(Guid programaId, RevisionDeGestion revision, CancellationToken ct)
    {
        if (!CuentaAutorizada()) return NotFound();
        var programa = await programas.ObtenerPorIdAsync(programaId, ct);
        if (programa is null) return NotFound();
        if (!programa.EsResponsable(revision.ActorId)
            || await conflictos.TieneConflictoAsync(revision.ActorId, revision.PostulanteId, ct))
            return Forbid();
        return NoContent();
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
        var programa = await programas.ObtenerPorIdAsync(programaId, ct);
        if (programa is null) return NotFound();
        var seleccion = await seleccionadas.ObtenerAsync(solicitud.PostulacionId, ct);
        var becario = await becarios.ObtenerPorPostulanteAsync(solicitud.PostulanteId, ct);
        var identificacion = becario?.Identificacion
            ?? (seleccion?.PostulanteId == solicitud.PostulanteId ? seleccion.Identificacion : null);
        return Ok(new { programa = programa.Nombre.Valor, identificacion = identificacion ?? "—" });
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

        var programa = await programas.ObtenerPorIdAsync(programaId, ct);
        if (programa is null) return NotFound();
        if (actor.ActorId == Guid.Empty || (actor.Rol != "Direccion"
            && (actor.Rol != "Coordinador" || !programa.EsResponsable(actor.ActorId))))
            return Forbid();

        var seleccion = await seleccionadas.ObtenerAsync(postulacionId, ct);
        if (seleccion is null || seleccion.ProgramaId != programaId) return NotFound();
        if (seleccion.TieneDiscrepancia || programa.Estado != EstadoPrograma.Vigente
            || programa.Configuracion?.Plazos?.DiasParaResponderOferta is not { } dias)
            return Conflict();

        var coberturaTotal = programa.Cobertura is CoberturaTotal;
        var vigentes = await becas.DelPostulanteAsync(seleccion.PostulanteId, null, ct);
        if (ServicioDeNoDobleBeneficio.Verificar(vigentes, coberturaTotal, programa.PermiteAcumulacion,
            seleccion.PeriodoAcademicoId).Impide)
            return UnprocessableEntity(new { motivo = "NoDobleBeneficio" });

        var universidad = await universidades.ObtenerPorIdAsync(seleccion.UniversidadId, ct);
        if (universidad is null) return NotFound();
        var costo = universidad.ObtenerCosto(seleccion.CarreraId, seleccion.PeriodoAcademicoId)?.Monto;
        var monto = CalculadoraDeMontoDeOferta.Calcular(programa.Cobertura, costo);
        if (monto.EsFallo) return UnprocessableEntity(new { motivo = "CostoDeMatriculaFaltante" });

        return Ok(new
        {
            seleccion.CicloId, seleccion.PostulanteId, seleccion.UniversidadId, seleccion.CarreraId, seleccion.PeriodoAcademicoId,
            origen = seleccion.Origen.ToString(), tipoDeCobertura = programa.Cobertura.Tipo.ToString(),
            monto = monto.Valor.Valor, costoDeReferencia = costo?.Valor, programa.PermiteAcumulacion,
            diasParaResponder = dias, duracionEnPeriodos = programa.Duracion.Valor, programa.ExigeCompromiso,
            carta = new
            {
                seleccion.NombreDelPostulante, seleccion.Identificacion, programa = programa.Nombre.Valor,
                universidad = universidad.Nombre.Valor,
                carrera = universidad.Carreras.FirstOrDefault(c => c.Id == seleccion.CarreraId)?.Nombre.Valor ?? "—",
                cobertura = TextosDeLaCarta.TextoDeCobertura(programa.Cobertura),
                condiciones = programa.Configuracion.Condiciones.Select(TextosDeLaCarta.TextoDeCondicion).ToArray()
            }
        });
    }

    public sealed record ActorDeEmision(Guid ActorId, string Rol);
    public sealed record DatosParaAceptar(Guid OfertaId, Guid PostulanteId, Guid PeriodoAcademicoId, bool CoberturaTotal);

    private bool CuentaAutorizada() => configuracion["GESTION_BECAS_PRESUPUESTO_CLIENT_ID"] is { Length: > 0 } cliente
        && User.HasClaim("azp", cliente);
}
