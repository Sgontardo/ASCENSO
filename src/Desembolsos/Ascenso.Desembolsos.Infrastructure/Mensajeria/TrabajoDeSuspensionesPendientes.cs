using System.Text.Json;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

public sealed class TrabajoDeSuspensionesPendientes(
    IServiceScopeFactory scopes,
    ILogger<TrabajoDeSuspensionesPendientes>? logger = null)
{
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(CancellationToken ct)
    {
        await using var lectura = scopes.CreateAsyncScope();
        var db = lectura.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        var disponibles = await (from p in db.Set<SuspensionPendienteFila>()
            join b in db.BecasParaPagos on p.BecaId equals b.BecaId
            where b.VersionFinanciera != null
            select p.Contenido).ToListAsync(ct);
        foreach (var contenido in disponibles)
        {
            try
            {
                await using var intento = scopes.CreateAsyncScope();
                var evento = JsonSerializer.Deserialize<AplicarSuspensionDeBeca>(contenido, OpcionesDeMensajeria.Json)!;
                var resultado = await intento.ServiceProvider.GetRequiredService<ISender>().Send(evento, ct);
                if (resultado.EsFallo)
                    logger?.LogWarning("No se pudo aplicar suspensión pendiente ({Codigo}): {Mensaje}",
                        resultado.Error.Codigo, resultado.Error.Mensaje);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error inesperado al aplicar una suspensión pendiente; se continuará con el lote.");
            }
        }
    }
}
