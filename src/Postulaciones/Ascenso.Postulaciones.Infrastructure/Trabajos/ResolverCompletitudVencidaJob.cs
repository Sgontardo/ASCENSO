using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Documentos;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Trabajos;

public sealed class ResolverCompletitudVencidaJob(IPersistenciaDeCompletitud persistencia, IProgramasParaCiclos programas,
    IReloj reloj, ILogger<ResolverCompletitudVencidaJob> logger)
{
    public const string Id = "resolver-completitud-vencida";
    private const int Lote = 200;

    [DisableConcurrentExecution(5)]
    public async Task EjecutarAsync(CancellationToken ct)
    {
        var ahora = reloj.AhoraUtc;
        await ResolverPendientesAsync(null, ahora, ct);
        foreach (var ciclo in await persistencia.CiclosVencidosAsync(ahora, ct))
        {
            await ResolverPendientesAsync(ciclo.Id, ahora, ct);
            try
            {
                var programa = await programas.ObtenerAsync(ciclo.ProgramaId, ct);
                if (programa is not null && programa.CoordinadorId != Guid.Empty)
                    await persistencia.ConfirmarResumenAsync(ciclo.Id, programa.CoordinadorId, ct);
                else
                    logger.LogWarning("El resumen de completitud del ciclo {Ciclo} espera un coordinador responsable.", ciclo.Id);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is (HttpRequestException or TimeoutException or TaskCanceledException))
            {
                logger.LogWarning("El resumen de completitud del ciclo {Ciclo} se reintentará al recuperar Programas.", ciclo.Id);
            }
        }
    }

    private async Task ResolverPendientesAsync(Guid? ciclo, DateTimeOffset ahora, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var horaActual = reloj.AhoraUtc;
            var ids = await persistencia.PendientesAsync(ciclo, horaActual < ahora ? horaActual : ahora, Lote, ct);
            if (ids.Count == 0) return;
            foreach (var id in ids)
                await persistencia.ResolverAsync(id, ciclo is null, ct);
        }
    }
}
