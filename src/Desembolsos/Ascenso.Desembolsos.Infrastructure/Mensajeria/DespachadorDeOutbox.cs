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

        procesados += await ReenviarPendientesParaProgramasAsync(lote, ct);
        return procesados;
    }

    /// <summary>
    /// F2: si Programas estuvo deshabilitado al procesarse un pago/devolución/cancelación por cierre de periodo,
    /// al habilitarlo posteriormente detecta los movimientos sin entrega registrada para ese destino y los reenvía.
    /// </summary>
    public async Task<int> ReenviarPendientesParaProgramasAsync(int lote = 50, CancellationToken ct = default)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var sp = alcance.ServiceProvider;
        var configuracion = sp.GetService<Microsoft.Extensions.Configuration.IConfiguration>();
        var destino = configuracion is null ? null : PublicadorParaProgramas.DestinoDesde(configuracion);
        if (destino is null || sp.GetService<IPublicadorDeIntegracion>() is not PublicadorParaProgramas publicador)
            return 0;

        var db = sp.GetRequiredService<DesembolsosDbContext>();
        var claveDestino = destino.AbsoluteUri;
        var pagado = nameof(Domain.Calendario.DesembolsoPagado);
        var devuelto = nameof(Domain.Calendario.DesembolsoDevuelto);
        var cancelado = nameof(Domain.Calendario.DesembolsoCancelado);

        var candidatos = await db.Outbox.AsNoTracking()
            .Where(o => o.ProcesadoEn != null
                && (o.TipoEvento == pagado
                    || o.TipoEvento == devuelto
                    || (o.TipoEvento == cancelado && EF.Functions.JsonContains(o.PayloadJson, """{"causa":"PeriodoCerrado"}""")))
                && !db.OutboxEntregas.Any(e => e.OutboxId == o.Id && e.Destino == claveDestino
                    && (e.Estado == OutboxEntregaFila.EstadoEntregado
                        || e.Estado == OutboxEntregaFila.EstadoRechazado
                        || e.Intentos >= MaximoDeIntentos)))
            .OrderBy(o => o.CreadoEn)
            .Take(lote)
            .ToListAsync(ct);

        var reenviados = 0;
        foreach (var mensaje in candidatos)
        {
            if (!PublicadorParaProgramas.EsMovimientoParaProgramas(mensaje))
                continue;
            try
            {
                await publicador.PublicarSoloEnProgramasAsync(mensaje, ct);
                reenviados++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo reenviar el movimiento histórico {MensajeId} a Programas; se reintentará.", mensaje.Id);
            }
        }

        return reenviados;
    }

    public async Task<bool> ProcesarAsync(Guid mensajeId, CancellationToken ct = default)
    {
        try
        {
            await using var alcance = _alcances.CreateAsyncScope();
            var sp = alcance.ServiceProvider;
            var db = sp.GetRequiredService<DesembolsosDbContext>();

            await using var transaccion = await db.Database.BeginTransactionAsync(ct);

            // FOR NO KEY UPDATE serializa el despacho sin bloquear el FOR KEY SHARE de la FK en outbox_entregas.
            var mensaje = (await db.Outbox
                .FromSql($"SELECT * FROM desembolsos.outbox WHERE id = {mensajeId} AND procesado_en IS NULL FOR NO KEY UPDATE SKIP LOCKED")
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
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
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

        if (mensaje.Intentos >= MaximoDeIntentos)
            _logger.LogError(ex,
                "El mensaje {MensajeId} ({TipoEvento}) alcanzó el máximo de {MaxIntentos} intentos y requiere intervención manual.",
                mensaje.Id, mensaje.TipoEvento, MaximoDeIntentos);
    }
}

public sealed class TrabajoDespacharOutbox
{
    public const string Id = "desembolsos-despachar-outbox";

    private readonly DespachadorDeOutbox _despachador;

    public TrabajoDespacharOutbox(DespachadorDeOutbox despachador) => _despachador = despachador;

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public Task Ejecutar(CancellationToken ct = default) => _despachador.ProcesarPendientesAsync(ct: ct);
}
