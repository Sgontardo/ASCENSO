using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.DobleBeneficio;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers;

[ApiController]
public sealed class CiclosController(ISender sender) : ControllerBase
{
    [HttpGet("ciclos/{cicloId:guid}/verificacion-doble-beneficio")]
    [Authorize(Policy = PoliticasDeAutorizacion.Postulante)]
    public async Task<IActionResult> VerificarDobleBeneficio(Guid cicloId, CancellationToken cancellationToken)
    {
        var resultado = await sender.Send(new VerificarElegibilidadParaPostularQuery(cicloId), cancellationToken);
        return ResultadoHttp.AActionResult(resultado);
    }
}
