using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Mensajeria;

/// <summary>
/// Entrega los mensajes pendientes del outbox transaccional (D-A1-05). Cada mensaje se procesa en su
/// propia transacción; la entrega es "al menos una vez": si la publicación falla, el mensaje queda
/// pendiente y se reintenta en la siguiente pasada.
/// </summary>
public sealed class DespachadorDeOutbox(
    IServiceScopeFactory alcances,
    ILogger<DespachadorDeOutbox> logger)
{
    /// <summary>Procesa hasta <paramref name="lote"/> mensajes pendientes, del más antiguo al más nuevo.</summary>
    public async Task<int> ProcesarPendientesAsync(int lote = 50, CancellationToken cancellationToken = default)
    {
        List<Guid> pendientes;
        await using (var alcance = alcances.CreateAsyncScope())
        {
            pendientes = await alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>().Outbox
                .Where(o => o.ProcesadoEn == null)
                .OrderBy(o => o.OcurridoEn)
                .Take(lote)
                .Select(o => o.EventoId)
                .ToListAsync(cancellationToken);
        }

        var procesados = 0;
        foreach (var eventoId in pendientes)
            if (await ProcesarAsync(eventoId, cancellationToken))
                procesados++;

        return procesados;
    }

    /// <summary>Procesa un mensaje. Devuelve false si falló (queda pendiente para reintentar).</summary>
    public async Task<bool> ProcesarAsync(Guid eventoId, CancellationToken cancellationToken = default)
    {
        await using var alcance = alcances.CreateAsyncScope();
        var sp = alcance.ServiceProvider;

        try
        {
            var db = sp.GetRequiredService<PostulacionesDbContext>();
            var mensaje = await db.Outbox.SingleOrDefaultAsync(o => o.EventoId == eventoId, cancellationToken);
            if (mensaje is null || mensaje.ProcesadoEn is not null)
                return true;

            await sp.GetRequiredService<IPublicadorDeIntegracion>().Publicar(mensaje, cancellationToken);

            mensaje.ProcesadoEn = sp.GetRequiredService<Application.Abstracciones.IReloj>().AhoraUtc;
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "No se pudo despachar el mensaje {EventoId} del outbox; se reintentará", eventoId);
            return false;
        }
    }
}

/// <summary>Trabajo recurrente de Hangfire que vacía el outbox.</summary>
public sealed class TrabajoDespacharOutbox(DespachadorDeOutbox despachador)
{
    public const string Id = "postulaciones-despachar-outbox";

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public Task Ejecutar() => despachador.ProcesarPendientesAsync();
}
