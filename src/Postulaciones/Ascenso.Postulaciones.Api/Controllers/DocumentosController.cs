using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DocumentosController(ISender sender, LimitesDeArchivos limites,
    IContextoDeUsuario usuario, IAuthorizationService autorizacion, IConfiguration configuracion) : ControllerBase
{
    [HttpGet("postulaciones/{id:guid}/documentos")]
    [Authorize]
    public async Task<IActionResult> Listar(Guid id, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ListarDocumentosQuery(id, await ObtenerAccesoAsync(permiteEvaluacion: false)), ct));

    [HttpPost("postulaciones/{id:guid}/documentos/{tipo}")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    [Consumes("multipart/form-data")]
    [LeerMultipartEnAccion]
    public Task<IActionResult> Cargar(Guid id, string tipo, CancellationToken ct) => CargarAsync(id, tipo, false, ct);

    [HttpPost("postulaciones/{id:guid}/documentos/{tipo}/subsanacion")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    [Consumes("multipart/form-data")]
    [LeerMultipartEnAccion]
    public Task<IActionResult> Subsanar(Guid id, string tipo, CancellationToken ct) => CargarAsync(id, tipo, true, ct);

    private async Task<IActionResult> CargarAsync(Guid id, string tipo, bool subsanacion, CancellationToken ct)
    {
        if (usuario.CuentaId is not { Length: > 0 } cuenta)
            return ResultadoHttp.MapearError(GestionDeDocumentos.FueraDeAlcance);

        var limite = HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (limite is { IsReadOnly: false })
            limite.MaxRequestBodySize = limites.MaximoSolicitud;
        if (Request.ContentLength > limites.MaximoSolicitud)
            return ResultadoHttp.MapearError(ValidadorArchivo.TamanoInvalido(limites.MaximoMb));
        if (!Request.HasFormContentType)
            return ResultadoHttp.MapearError(ValidadorArchivo.FormatoInvalido(limites.MaximoMb));

        IFormCollection formulario;
        try
        {
            HttpContext.Features.Set<IFormFeature>(new FormFeature(Request, new FormOptions
            {
                MultipartBodyLengthLimit = limites.MaximoSolicitud,
                ValueCountLimit = 1
            }));
            formulario = await Request.ReadFormAsync(ct);
        }
        catch (InvalidDataException)
        {
            return ResultadoHttp.MapearError(ValidadorArchivo.TamanoInvalido(limites.MaximoMb));
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return ResultadoHttp.MapearError(ValidadorArchivo.TamanoInvalido(limites.MaximoMb));
        }
        catch (IOException) when (!ct.IsCancellationRequested)
        {
            return ResultadoHttp.MapearError(ValidadorArchivo.FormatoInvalido(limites.MaximoMb));
        }

        var archivo = formulario.Files.Count == 1 ? formulario.Files.GetFile("archivo") : null;
        if (archivo is null)
            return ResultadoHttp.MapearError(ValidadorArchivo.FormatoInvalido(limites.MaximoMb));
        await using var flujo = archivo.OpenReadStream();
        var resultado = await sender.Send(new CargarDocumentoCommand(id, tipo, cuenta, flujo, archivo.FileName, archivo.ContentType, subsanacion), ct);
        return ResultadoHttp.AActionResult(resultado, version => CreatedAtAction(nameof(Enlace),
            new { id, tipo, numero = version.Numero }, version));
    }

    [HttpGet("postulaciones/{id:guid}/documentos/{tipo}/versiones/{numero:int:min(1)}/enlace")]
    [Authorize]
    public async Task<IActionResult> Enlace(Guid id, string tipo, int numero, CancellationToken ct) =>
        ResultadoHttp.AActionResult(await sender.Send(new ObtenerEnlaceQuery(id, tipo, numero,
            await ObtenerAccesoAsync(permiteEvaluacion: true)), ct));

    private async Task<AccesoDocumental> ObtenerAccesoAsync(bool permiteEvaluacion)
    {
        var postulante = (await autorizacion.AuthorizeAsync(User, PoliticasDeAutorizacion.Postulante)).Succeeded;
        var coordinador = (await autorizacion.AuthorizeAsync(User, PoliticasDeAutorizacion.CoordinadorDelPrograma)).Succeeded;
        var clienteDeEvaluacion = configuracion["POSTULACIONES_EVALUACION_CLIENT_ID"];
        var evaluacion = permiteEvaluacion && !string.IsNullOrWhiteSpace(clienteDeEvaluacion)
            && User.HasClaim("azp", clienteDeEvaluacion)
            && (await autorizacion.AuthorizeAsync(User, PoliticasDeAutorizacion.ServicioInterno)).Succeeded;
        return new AccesoDocumental(usuario.CuentaId ?? "", postulante, coordinador, evaluacion);
    }
}
