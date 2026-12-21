using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Conclusion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

// D14: la lista por fecha no identifica el periodo. Nunca inferir ausencia de pagos.
internal sealed class ConsultaFinancieraIndisponible : IConsultaDeDesembolsosPendientes
{
    public Task<bool?> HayProgramados(Guid becaId, Guid periodoId, CancellationToken ct) => Task.FromResult<bool?>(null);
}

public sealed class ProcesoDeConclusion(IServiceScopeFactory scopes, IBecasQueries consultas, ILogger<ProcesoDeConclusion> log)
{
    public async Task Ejecutar(bool fin, CancellationToken ct)
    {
        Guid? despues = null;
        var fallos = 0;
        while (true)
        {
            var lote = await consultas.CandidatasAsync(fin, despues, ct);
            if (lote.Count == 0) break;
            foreach (var id in lote)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ProcesarConclusion>().Ejecutar(id, fin, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    log.LogError(ex, "Falló el procesamiento de la beca {BecaId}", id);
                    fallos++;
                }
            }
            despues = lote[^1];
        }
        if (fallos > 0) throw new InvalidOperationException($"Quedan {fallos} becas por reintentar.");
    }
}
