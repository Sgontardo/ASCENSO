using Ascenso.Programas.Api.Common;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Historial;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers;

[ApiController]
[Route("api/programas")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaBeneficiosParaPostular)]
public sealed class BeneficiosParaPostularController(ISender sender) : ControllerBase
{
    [HttpPost("beneficios-para-postular")]
    public async Task<ActionResult<IReadOnlyList<BeneficioParaPostularDto>>> ConsultarBecas(
        ConsultarBeneficiosParaPostular consulta, CancellationToken ct)
    {
        var resultado = await sender.Send(consulta, ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }

    [HttpGet("{programaId:guid}/configuracion-para-postular")]
    public async Task<ActionResult<ConfiguracionParaPostularDto>> ConsultarPrograma(Guid programaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarConfiguracionParaPostular(programaId), ct);
        return resultado.EsFallo ? resultado.ToProblemDetails() : Ok(resultado.Valor);
    }
}
