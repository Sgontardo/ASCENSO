using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Pausas;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

public sealed class ProcesoDeInicioDePausas(IServiceScopeFactory scopes, IConsultasDePausa consultas,
    IReloj reloj, TimeZoneInfo zona, ILogger<ProcesoDeInicioDePausas> log)
{
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(CancellationToken ct)
    {
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.Ahora, zona).Date);
        Guid? despues = null;
        var fallos = 0;
        while (true)
        {
            var lote = await consultas.PorAplicar(hoy, despues, ct);
            if (lote.Length == 0) break;
            foreach (var (solicitud, beca) in lote)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ProcesarInicioDePausas>().Procesar(solicitud, beca, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    fallos++;
                    log.LogError(ex, "No se pudo procesar la pausa {SolicitudId}", solicitud);
                }
                despues = solicitud;
            }
        }
        if (fallos > 0) throw new InvalidOperationException($"Quedaron {fallos} pausas por reintentar.");
    }
}
