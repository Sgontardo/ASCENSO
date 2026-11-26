using Ascenso.Evaluacion.Application.Rankings.Vencimiento;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Hangfire;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Infrastructure.Mensajeria;

/// <summary>
/// Trabajo recurrente de Hangfire (cada hora) que avisa una sola vez de las evaluaciones adicionales vencidas sin
/// enviar, actuando como el actor Sistema (HU-22 FA-4, RF-26, RD-94).
/// </summary>
public sealed class TrabajoAlertarEvaluacionesAdicionalesVencidas
{
    public const string Id = "evaluacion-alertar-adicionales-vencidas";

    private readonly IServiceScopeFactory _alcances;

    public TrabajoAlertarEvaluacionesAdicionalesVencidas(IServiceScopeFactory alcances) => _alcances = alcances;

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(CancellationToken ct = default)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var sp = alcance.ServiceProvider;
        sp.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(Guid.NewGuid().ToString("N"));
        await sp.GetRequiredService<ISender>().Send(new AlertarEvaluacionesAdicionalesVencidas(), ct);
    }
}
