using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Infrastructure.Eventos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Desembolsos.Api.Controllers;

/// <summary>Entrada de los eventos de otras áreas (Área 5). Solo clientes de servicio con el rol Integracion.</summary>
[ApiController]
[Route("internos/eventos")]
[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracion)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class IntegracionEventosController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly BecaEventosAdapter _adaptador;

    public IntegracionEventosController(ISender mediator, BecaEventosAdapter adaptador)
    {
        _mediator = mediator;
        _adaptador = adaptador;
    }

    /// <summary>202 si se aplicó, se ignoró por idempotencia o es un tipo que aún no se consume. 409 si debe reintentarse.</summary>
    [HttpPost]
    public async Task<IActionResult> Recibir([FromBody] SobreDeEvento? sobre, CancellationToken ct)
    {
        var comando = _adaptador.Traducir(sobre);
        if (comando.EsFallo)
            return ResultadoHttp.Problema(comando.Error);
        if (comando.Valor is null)
            return Accepted();

        var resultado = await _mediator.Send(comando.Valor, ct);
        return resultado.EsExito ? Accepted() : ResultadoHttp.Problema(resultado.Error);
    }
}
