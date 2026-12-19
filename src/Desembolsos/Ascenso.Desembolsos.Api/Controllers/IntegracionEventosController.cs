using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Infrastructure.Eventos;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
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
        if (sobre is not null && string.Equals(sobre.Tipo?.Trim(), "BecaSuspendida", StringComparison.OrdinalIgnoreCase))
        {
            var suspension = _adaptador.Suspension(sobre);
            if (suspension.EsFallo)
                return ResultadoHttp.Problema(suspension.Error);
            Result resultadoSuspension;
            if (sobre.BaseFinanciera is { } baseFinanciera)
            {
                if (baseFinanciera.Length != 2 || baseFinanciera.Any(e => e is null || e.Origen != sobre.Origen))
                    return BadRequest();
                var otorgada = _adaptador.Traducir(baseFinanciera[0]);
                var activada = _adaptador.Traducir(baseFinanciera[1]);
                if (otorgada.EsFallo || activada.EsFallo || otorgada.Valor is null || activada.Valor is null)
                    return BadRequest();
                resultadoSuspension = await _mediator.Send(new Application.Calendario.RecuperarBaseFinanciera(
                    suspension.Valor, otorgada.Valor, activada.Valor), ct);
            }
            else
                resultadoSuspension = await _mediator.Send(suspension.Valor, ct);

            if (resultadoSuspension.EsFallo)
                return ResultadoHttp.Problema(resultadoSuspension.Error);

            var datos = suspension.Valor;
            var alta = await _mediator.Send(new RegistrarRevisionPorSuspension(datos.EventoId, datos.BecaId.Valor,
                datos.Suspension.SuspensionId, datos.ProgramaId, datos.Suspension.Tipo, datos.Suspension.Motivo,
                datos.Suspension.FechaDeRevision, datos.Instante.ToUniversalTime(), datos.VersionDeEstado), ct);
            return alta.EsExito ? Accepted() : ResultadoHttp.Problema(alta.Error);
        }
        if (sobre is not null && string.Equals(sobre.Tipo?.Trim(), "BecaReactivada", StringComparison.OrdinalIgnoreCase))
        {
            var reactivacion = _adaptador.Reactivacion(sobre);
            if (reactivacion.EsFallo) return ResultadoHttp.Problema(reactivacion.Error);
            var aplicado = await _mediator.Send(reactivacion.Valor, ct);
            return aplicado.EsExito ? Accepted() : ResultadoHttp.Problema(aplicado.Error);
        }
        var revision = _adaptador.TraducirRevisionOCierre(sobre);
        if (revision.EsFallo)
            return ResultadoHttp.Problema(revision.Error);
        if (revision.Valor is { } comandoDeRevisionOCierre)
        {
            var aplicado = await _mediator.Send(comandoDeRevisionOCierre, ct);
            return aplicado.EsExito ? Accepted() : ResultadoHttp.Problema(aplicado.Error);
        }
        var comando = _adaptador.Traducir(sobre);
        if (comando.EsFallo)
            return ResultadoHttp.Problema(comando.Error);
        if (comando.Valor is null)
            return Accepted();

        var resultado = await _mediator.Send(comando.Valor, ct);
        return resultado.EsExito ? Accepted() : ResultadoHttp.Problema(resultado.Error);
    }
}
