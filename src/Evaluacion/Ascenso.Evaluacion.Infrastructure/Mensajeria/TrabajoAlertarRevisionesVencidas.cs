using Ascenso.Evaluacion.Application.Revision.Vencimiento;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Hangfire;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Infrastructure.Mensajeria;

/// <summary>
/// Trabajo recurrente de Hangfire (cada hora) que detecta ciclos con fecha límite de revisión vencida y
/// evaluaciones pendientes, actuando como el actor Sistema (HU-19 FA-3, RF-26, RD-78).
/// </summary>
public sealed class TrabajoAlertarRevisionesVencidas
{
    public const string Id = "evaluacion-alertar-revisiones-vencidas";

    private readonly IServiceScopeFactory _alcances;

    public TrabajoAlertarRevisionesVencidas(IServiceScopeFactory alcances) => _alcances = alcances;

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(CancellationToken ct = default)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var sp = alcance.ServiceProvider;
        sp.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(Guid.NewGuid().ToString("N"));
        await sp.GetRequiredService<ISender>().Send(new AlertarRevisionesVencidas(), ct);
    }
}
