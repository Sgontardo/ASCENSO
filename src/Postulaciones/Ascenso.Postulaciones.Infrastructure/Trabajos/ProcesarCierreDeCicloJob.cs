using Ascenso.Postulaciones.Application.Ciclos;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Infrastructure.Trabajos;

public sealed class ProcesarCierreDeCicloJob(ProcesarCierreDeCiclo proceso)
{
    [DisableConcurrentExecution("postulaciones:cierre:{0}", 5)]
    [AutomaticRetry(Attempts = 0)]
    public Task EjecutarAsync(Guid cicloId, CancellationToken ct) => proceso.EjecutarAsync(cicloId, ct);
}

internal sealed class ColaDeCierresHangfire(IServiceProvider servicios) : IColaDeCierres
{
    public string? Encolar(Guid cicloId) => servicios.GetService<IBackgroundJobClient>()
        ?.Enqueue<ProcesarCierreDeCicloJob>(trabajo => trabajo.EjecutarAsync(cicloId, CancellationToken.None));
}
