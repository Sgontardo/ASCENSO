using Hangfire;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;

public sealed class EncoladorDeReportes(IBackgroundJobClient? cliente = null) : IEncoladorDeReportes
{
    public bool Disponible => cliente != null;
    public void Encolar(Guid id) => cliente!.Enqueue<GenerarReporteFinancieroJob>(j => j.Ejecutar(id, CancellationToken.None));
}

public sealed class GenerarReporteFinancieroJob(GeneradorDeReporteFinanciero generador,
    DesembolsosDbContext db, IReloj reloj, IAlmacenDeArchivos almacen, IEncoladorDeReportes cola)
{
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(Guid id, CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromMinutes(10));
        await generador.Ejecutar(id, limite.Token);
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Mantener(CancellationToken ct)
    {
        var ahora = reloj.Ahora;
        var vencido = ahora.AddMinutes(-15);
        await db.ReportesFinancieros.Where(x => x.Estado == "EnProceso" && x.IniciadoEn < vencido)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Estado, "Fallido").SetProperty(x => x.IniciadoEn, (DateTimeOffset?)null), ct);
        if (cola.Disponible)
        {
            var pendientes = await db.ReportesFinancieros.Where(x => x.Estado == "Pendiente" && x.SegundoPlano &&
                (x.ReencoladoEn == null || x.ReencoladoEn < vencido) &&
                x.SolicitadoEn < ahora.AddMinutes(-2)).OrderBy(x => x.SolicitadoEn).Take(100).Select(x => x.Id).ToListAsync(ct);
            foreach (var id in pendientes)
            {
                var reservado = await db.ReportesFinancieros.Where(x => x.Id == id && x.Estado == "Pendiente"
                        && (x.ReencoladoEn == null || x.ReencoladoEn < vencido))
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.ReencoladoEn, ahora), ct);
                if (reservado == 1)
                    cola.Encolar(id);
            }
        }
        var caducados = await db.ReportesFinancieros.AsNoTracking()
            .Where(x => x.ExpiraEn <= ahora && x.RutaArchivo != null)
            .OrderBy(x => x.ExpiraEn).Take(100)
            .Select(x => new { x.Id, x.RutaArchivo }).ToListAsync(ct);
        foreach (var fila in caducados)
        {
            try
            {
                await almacen.Eliminar(fila.RutaArchivo!, ct);
                await db.ReportesFinancieros.Where(x => x.Id == fila.Id)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.RutaArchivo, (string?)null), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // Se reintentará en la próxima corrida de mantenimiento sin bloquear el resto del lote.
            }
        }
    }
}
