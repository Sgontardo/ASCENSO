using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
[Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]
public sealed class ResultadosExternosController(IResultadosExternos resultados, IConfiguration configuracion) : ControllerBase
{
    [HttpPost("integracion/eventos/resultados-postulacion")]
    public async Task<IActionResult> Registrar(SobreDeResultado evento, CancellationToken ct)
    {
        var clave = evento.Tipo switch
        {
            ResultadoExterno.Rechazada => "POSTULACIONES_EVALUACION_CLIENT_ID",
            ResultadoExterno.OfertaEmitida or ResultadoExterno.DobleBeneficio => "POSTULACIONES_PROGRAMAS_CLIENT_ID",
            _ => null
        };
        if (clave is null) return BadRequest("Tipo de resultado desconocido.");
        if (configuracion[clave] is not { Length: > 0 } cliente || !User.HasClaim("azp", cliente)) return Forbid();
        var datos = evento.Contenido;
        if (evento.EventoId == Guid.Empty || evento.OcurridoEn == default || datos is null ||
            datos.PostulacionId == Guid.Empty || datos.ProgramaId == Guid.Empty || datos.CicloId == Guid.Empty ||
            datos.PostulanteId == Guid.Empty || evento.Tipo == ResultadoExterno.OfertaEmitida &&
            (datos.OfertaId is null || datos.OfertaId == Guid.Empty))
            return BadRequest("Resultado de postulación incompleto.");
        await resultados.RegistrarAsync(new(evento.EventoId, evento.Tipo, evento.OcurridoEn.ToUniversalTime(),
            datos.PostulacionId, datos.ProgramaId, datos.CicloId, datos.PostulanteId,
            evento.Tipo == ResultadoExterno.OfertaEmitida ? datos.OfertaId : null), ct);
        return NoContent();
    }

    [HttpGet("integracion/postulaciones/{id:guid}/datos-de-seleccion")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DatosDeSeleccion(Guid id, [FromServices] IExpedientesDeEvaluacion expedientes,
        CancellationToken ct)
    {
        if (configuracion["POSTULACIONES_PROGRAMAS_CLIENT_ID"] is not { Length: > 0 } cliente
            || !User.HasClaim("azp", cliente)) return Forbid();
        var datos = await expedientes.ObtenerDatosDeSeleccionAsync(id, ct);
        return datos is null ? NotFound() : Ok(datos);
    }

    public sealed record SobreDeResultado(Guid EventoId, string Tipo, DateTimeOffset OcurridoEn, ContenidoDelResultado? Contenido);
    public sealed record ContenidoDelResultado(Guid PostulacionId, Guid ProgramaId, Guid CicloId, Guid PostulanteId, Guid? OfertaId);
}
