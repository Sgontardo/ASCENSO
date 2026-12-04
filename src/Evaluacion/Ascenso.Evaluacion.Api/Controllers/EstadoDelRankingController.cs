using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Api.Controllers;

[ApiController]
[Authorize(Policy = ConfiguracionDeSeguridad.ConsultaDeEmision)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EstadoDelRankingController(IRankingRepository rankings) : ControllerBase
{
    [HttpGet("api/evaluacion/ciclos/{ciclo:guid}/ranking/emitido")]
    public async Task<IActionResult> Obtener(Guid ciclo, CancellationToken ct) =>
        Ok((await rankings.ObtenerDelCiclo(new CicloId(ciclo), ct))?.Estado == EstadoRanking.Emitido);
}
