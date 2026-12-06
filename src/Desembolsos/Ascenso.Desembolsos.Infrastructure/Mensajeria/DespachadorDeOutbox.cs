using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

/// <summary>
/// Publica los mensajes del outbox hacia el Área 6, al menos una vez. Cada mensaje va en su propia
/// transacción con SKIP LOCKED: dos despachadores a la vez no lo entregan dos veces.
/// </summary>
public sealed class DespachadorDeOutbox
{
    public const int MaximoDeIntentos = 10;
    public const string ManejadorDeDespacho = "despachador-outbox";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<DespachadorDeOutbox> _logger;

    public DespachadorDeOutbox(IServiceScopeFactory alcances, ILogger<DespachadorDeOutbox> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    public async Task<int> ProcesarPendientesAsync(int lote = 50, CancellationToken ct = default)
    {
        List<Guid> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
        {
            pendientes = await alcance.ServiceProvider.GetRequiredService<DesembolsosDbContext>().Outbox
                .AsNoTracking()
                .Where(o => o.ProcesadoEn == null && o.Intentos < MaximoDeIntentos)
                .OrderBy(o => o.CreadoEn)
                .Take(lote)
                .Select(o => o.Id)
                .ToListAsync(ct);
        }

        var procesados = 0;
        foreach (var id in pendientes)
            if (await ProcesarAsync(id, ct))
                procesados++;

        return procesados;
    }

    public async Task<bool> ProcesarAsync(Guid mensajeId, CancellationToken ct = default)
    {
        try
        {
            await using var alcance = _alcances.CreateAsyncScope();
            var sp = alcance.ServiceProvider;
            var db = sp.GetRequiredService<DesembolsosDbContext>();

            await using var transaccion = await db.Database.BeginTransactionAsync(ct);

            // Bloquea la fila; si otro despachador la tiene, no se devuelve y no se publica dos veces.
            var mensaje = (await db.Outbox
                .FromSql($"SELECT * FROM desembolsos.outbox WHERE id = {mensajeId} AND procesado_en IS NULL FOR UPDATE SKIP LOCKED")
                .ToListAsync(ct)).SingleOrDefault();
            if (mensaje is null)
                return true;

            await sp.GetRequiredService<IPublicadorDeIntegracion>().Publicar(mensaje, ct);

            foreach (var manejador in sp.GetServices<IManejadorDeOutbox>())
            {
                if (manejador.PuedeManejar(mensaje.TipoEvento))
                    await manejador.ManejarAsync(mensaje, ct);
            }

            var ahora = sp.GetRequiredService<IReloj>().Ahora;
            mensaje.ProcesadoEn = ahora;
            db.EventosProcesados.Add(new EventoProcesadoFila
            {
                Manejador = ManejadorDeDespacho, EventoId = mensaje.Id, ProcesadoEn = ahora
            });

            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo despachar el mensaje {MensajeId} del outbox; se reintentará", mensajeId);
            await RegistrarFalla(mensajeId, ex, ct);
            return false;
        }
    }

    private async Task RegistrarFalla(Guid mensajeId, Exception ex, CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        var mensaje = await db.Outbox.SingleOrDefaultAsync(o => o.Id == mensajeId, ct);
        if (mensaje is null)
            return;

        mensaje.Intentos++;
        mensaje.UltimoError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
        await db.SaveChangesAsync(ct);
    }
}

public sealed class TrabajoDespacharOutbox
{
    public const string Id = "desembolsos-despachar-outbox";

    private readonly DespachadorDeOutbox _despachador;

    public TrabajoDespacharOutbox(DespachadorDeOutbox despachador) => _despachador = despachador;

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public Task Ejecutar() => _despachador.ProcesarPendientesAsync();
}
