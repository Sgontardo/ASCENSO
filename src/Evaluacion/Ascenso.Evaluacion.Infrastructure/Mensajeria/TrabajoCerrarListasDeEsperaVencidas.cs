using Ascenso.Evaluacion.Application.ListasDeEspera.Vencimiento;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Infrastructure.Mensajeria;

/// <summary>
/// Trabajo recurrente de Hangfire (cada hora) que cierra las listas de espera cuya vigencia llegó, como actor
/// Sistema (HU-25 FA-3, RF-26, RD-110, RD-111). Cada ciclo se cierra en su propio alcance y transacción.
/// </summary>
public sealed class TrabajoCerrarListasDeEsperaVencidas(IServiceScopeFactory alcances)
{
    public const string Id = "evaluacion-cerrar-listas-espera-vencidas";

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(CancellationToken ct = default)
    {
        await using var alcance = alcances.CreateAsyncScope();
        var sp = alcance.ServiceProvider;
        sp.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(Guid.NewGuid().ToString("N"));
        await sp.GetRequiredService<CerrarListasDeEsperaVencidas>().EjecutarAsync(ct);
    }
}
