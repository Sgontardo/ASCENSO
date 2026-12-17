using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Application.Revisiones;

public interface IEjecutarAvisoDeRevision
{
    Task<Result> Ejecutar(Guid suspensionId, CancellationToken ct);
}

public sealed class AlertarRevisionesDeSuspensionService(IRevisionesDeSuspensionQueries consultas,
    IEjecutarAvisoDeRevision avisos, IReloj reloj, PoliticaDeAvisos politica, TimeZoneInfo zona,
    ILogger<AlertarRevisionesDeSuspensionService> logger)
{
    public async Task Ejecutar(CancellationToken ct)
    {
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.Ahora, zona).DateTime);
        foreach (var id in await consultas.CandidatasParaAviso(hoy, politica, ct))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var resultado = await avisos.Ejecutar(id, ct);
                if (resultado.EsFallo)
                    logger.LogWarning("No se registró el aviso para la suspensión {SuspensionId}: {Codigo}", id, resultado.Error.Codigo);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Falló el registro del aviso para la suspensión {SuspensionId}", id);
            }
        }
    }
}
