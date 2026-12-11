using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Universidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
[Route("internos/ensayo/programas/{programaId:guid}/cartas/{ofertaId:guid}")]
public sealed class CartasDeEnsayoController(IGeneradorDeCartaDeOtorgamiento generador, IAlmacenDeDocumentos almacen,
    IConfiguration configuracion, IWebHostEnvironment ambiente) : ControllerBase
{
    [HttpGet("~/internos/otorgamiento/programas/{programaId:guid}/cartas/{ofertaId:guid}")]
    public async Task<IActionResult> Leer(Guid programaId, Guid ofertaId, [FromQuery] bool ensayo, CancellationToken ct)
    {
        if (!CuentaDeGestionAutorizada() || (ensayo && !Autorizado())) return NotFound();
        var ruta = ensayo ? Ruta(programaId, ofertaId) : $"cartas/{programaId}/{ofertaId}.pdf";
        var contenido = await almacen.LeerAsync(ruta, ct);
        return contenido is null ? NotFound() : File(contenido, "application/pdf");
    }

    [HttpPut]
    public async Task<IActionResult> Guardar(Guid programaId, Guid ofertaId, DatosDeLaCarta datos, CancellationToken ct)
    {
        if (!Autorizado()) return NotFound();
        var ruta = Ruta(programaId, ofertaId);
        var contenido = generador.Generar(datos);
        await almacen.GuardarAsync(contenido, ruta, "application/pdf", ct);
        return Ok(new { ruta, tamano = contenido.LongLength });
    }

    [HttpDelete]
    public async Task<IActionResult> Eliminar(Guid programaId, Guid ofertaId, CancellationToken ct)
    {
        if (!Autorizado()) return NotFound();
        try
        {
            await almacen.EliminarAsync(Ruta(programaId, ofertaId), ct);
        }
        catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // Una compensación repetida puede encontrar la carta ya eliminada.
        }
        return NoContent();
    }

    private bool Autorizado() => ambiente.IsDevelopment()
        && bool.TryParse(configuracion["Otorgamiento:EnsayoHabilitado"], out var habilitado) && habilitado
        && CuentaDeGestionAutorizada();

    private bool CuentaDeGestionAutorizada() =>
        configuracion["GESTION_BECAS_PRESUPUESTO_CLIENT_ID"] is { Length: > 0 } cliente
        && User.HasClaim("azp", cliente);

    private static string Ruta(Guid programaId, Guid ofertaId) => $"cartas/ensayo/{programaId}/{ofertaId}.pdf";
}
