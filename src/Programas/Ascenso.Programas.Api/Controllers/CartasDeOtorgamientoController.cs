using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]
[Route("internos/ensayo/programas/{programaId:guid}/cartas/{ofertaId:guid}")]
public sealed class CartasDeOtorgamientoController(IGeneradorDeCartaDeOtorgamiento generador, IAlmacenDeDocumentos almacen,
    IConfiguration configuracion, IWebHostEnvironment ambiente) : ControllerBase
{
    private const string RutaGestion = "~/internos/otorgamiento/programas/{programaId:guid}/cartas/{ofertaId:guid}/gestion";

    [HttpGet(RutaGestion)]
    public async Task<IActionResult> LeerDeGestion(Guid programaId, Guid ofertaId, CancellationToken ct)
    {
        if (!CuentaDeGestionAutorizada()) return NotFound();
        var contenido = await almacen.LeerAsync(ReferenciaDeGestion(programaId, ofertaId), ct);
        return contenido is null ? NotFound() : File(contenido, "application/pdf");
    }

    [HttpPut(RutaGestion)]
    public Task<IActionResult> GuardarDeGestion(Guid programaId, Guid ofertaId, DatosDeLaCarta datos, CancellationToken ct)
        => GuardarCarta(ReferenciaDeGestion(programaId, ofertaId), datos, PuedeEscribirGestion(), ct);

    [HttpDelete(RutaGestion)]
    public Task<IActionResult> EliminarDeGestion(Guid programaId, Guid ofertaId, CancellationToken ct)
        => EliminarCarta(ReferenciaDeGestion(programaId, ofertaId), PuedeEscribirGestion(), ct);

    [HttpGet("~/internos/otorgamiento/programas/{programaId:guid}/cartas/{ofertaId:guid}")]
    public async Task<IActionResult> Leer(Guid programaId, Guid ofertaId, [FromQuery] bool ensayo, CancellationToken ct)
    {
        if (!CuentaDeGestionAutorizada() || (ensayo && !Autorizado())) return NotFound();
        var ruta = ensayo ? Ruta(programaId, ofertaId) : $"cartas/{programaId}/{ofertaId}.pdf";
        var contenido = await almacen.LeerAsync(ruta, ct);
        return contenido is null ? NotFound() : File(contenido, "application/pdf");
    }

    [HttpPut]
    public Task<IActionResult> Guardar(Guid programaId, Guid ofertaId, DatosDeLaCarta datos, CancellationToken ct)
        => GuardarCarta(Ruta(programaId, ofertaId), datos, Autorizado(), ct);

    private async Task<IActionResult> GuardarCarta(string ruta, DatosDeLaCarta datos, bool autorizado, CancellationToken ct)
    {
        if (!autorizado) return NotFound();
        var contenido = generador.Generar(datos);
        await almacen.GuardarAsync(contenido, ruta, "application/pdf", ct);
        return Ok(new { ruta, tamano = contenido.LongLength });
    }

    [HttpDelete]
    public Task<IActionResult> Eliminar(Guid programaId, Guid ofertaId, CancellationToken ct)
        => EliminarCarta(Ruta(programaId, ofertaId), Autorizado(), ct);

    private async Task<IActionResult> EliminarCarta(string ruta, bool autorizado, CancellationToken ct)
    {
        if (!autorizado) return NotFound();
        try
        {
            await almacen.EliminarAsync(ruta, ct);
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

    private bool PuedeEscribirGestion() => CuentaDeGestionAutorizada()
        && DependencyInjection.EscrituraDeOtorgamientoPausada(configuracion);

    private static string ReferenciaDeGestion(Guid programaId, Guid ofertaId) => $"cartas/gestion/{programaId}/{ofertaId}.pdf";
}
