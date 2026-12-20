using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

/// <summary>
/// Reserva cada mensaje antes de publicar sin mantener una transacción durante la red.
/// Si el proceso cae, la reserva caduca. Los receptores deduplican por eventoId.
/// </summary>
public sealed class DespachadorDeOutbox
{
    public const int MaximoDeIntentos = 10;

    // Deja margen para persistir la respuesta antes de que otro worker pueda tomar la reserva.
    private static CancellationTokenSource LimitarEnvio(CancellationToken ct)
    {
        var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromMinutes(4));
        return limite;
    }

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
                .Where(o => o.ProcesadoEn == null && o.Intentos < MaximoDeIntentos
                    && (o.ReservadoHasta == null || o.ReservadoHasta <= DateTimeOffset.UtcNow))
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
                && (o.ReservadoHasta == null || o.ReservadoHasta <= DateTimeOffset.UtcNow)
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
            var reserva = Guid.NewGuid();
            if (!await Reservar(db, mensaje.Id, reserva, historico: true, ct))
                continue;
            try
            {
                using var limite = LimitarEnvio(ct);
                await publicador.PublicarSoloEnProgramasAsync(mensaje, limite.Token);
                reenviados++;
                await Liberar(db, mensaje.Id, reserva);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                await Liberar(db, mensaje.Id, reserva);
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo reenviar el movimiento histórico {MensajeId} a Programas; se reintentará.", mensaje.Id);
                await LiberarConRetrasoHistorico(db, mensaje.Id, reserva, claveDestino);
            }
        }

        return reenviados;
    }

    private static async Task LiberarConRetrasoHistorico(DesembolsosDbContext db, Guid id, Guid reserva, string claveDestino)
    {
        var intentos = await db.OutboxEntregas.AsNoTracking()
            .Where(e => e.OutboxId == id && e.Destino == claveDestino)
            .Select(e => e.Intentos)
            .SingleOrDefaultAsync(CancellationToken.None);
        var retraso = RetrasoDeReintento(intentos);
        DateTimeOffset? proximoIntento = retraso > TimeSpan.Zero ? DateTimeOffset.UtcNow + retraso : null;
        await db.Outbox.Where(o => o.Id == id && o.ReservaId == reserva)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.ReservaId, (Guid?)null)
                .SetProperty(o => o.ReservadoHasta, proximoIntento), CancellationToken.None);
    }

    // UPDATE atómico y autoconfirmado. Solo el titular puede finalizar la entrega.
    private static async Task<bool> Reservar(DesembolsosDbContext db, Guid id, Guid reserva, bool historico, CancellationToken ct)
        => await db.Outbox.Where(o => o.Id == id && (o.ProcesadoEn != null) == historico
                && (o.ReservadoHasta == null || o.ReservadoHasta <= DateTimeOffset.UtcNow))
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.ReservaId, reserva)
                .SetProperty(o => o.ReservadoHasta, o => DateTimeOffset.UtcNow.AddMinutes(5)), ct) == 1;

    private static Task Liberar(DesembolsosDbContext db, Guid id, Guid reserva)
        => db.Outbox.Where(o => o.Id == id && o.ReservaId == reserva)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.ReservaId, (Guid?)null)
                .SetProperty(o => o.ReservadoHasta, (DateTimeOffset?)null), CancellationToken.None);

    public async Task<bool> ProcesarAsync(Guid mensajeId, CancellationToken ct = default)
    {
        var reserva = Guid.NewGuid();
        await using var alcance = _alcances.CreateAsyncScope();
        var sp = alcance.ServiceProvider;
        var db = sp.GetRequiredService<DesembolsosDbContext>();
        if (!await Reservar(db, mensajeId, reserva, historico: false, ct))
            return true;
        try
        {
            var envio = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == mensajeId, ct);
            using (var limite = LimitarEnvio(ct))
                await sp.GetRequiredService<IPublicadorDeIntegracion>().Publicar(envio, limite.Token);

            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            var mensaje = (await db.Outbox
                .FromSql($"SELECT * FROM desembolsos.outbox WHERE id = {mensajeId} AND reserva_id = {reserva} AND procesado_en IS NULL FOR NO KEY UPDATE")
                .ToListAsync(ct)).SingleOrDefault();
            if (mensaje is null)
                return false;

            foreach (var manejador in sp.GetServices<IManejadorDeOutbox>())
            {
                if (manejador.PuedeManejar(mensaje.TipoEvento))
                    await manejador.ManejarAsync(mensaje, ct);
            }

            var ahora = sp.GetRequiredService<IReloj>().Ahora;
            mensaje.ReservaId = null;
            mensaje.ReservadoHasta = null;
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
            await Liberar(db, mensajeId, reserva);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo despachar el mensaje {MensajeId} del outbox; se reintentará", mensajeId);
            await RegistrarFalla(mensajeId, reserva, ex, CancellationToken.None);
            return false;
        }
    }

    private static TimeSpan RetrasoDeReintento(int intentos) => intentos switch
    {
        <= 1 => TimeSpan.Zero,
        2 => TimeSpan.FromMinutes(2),
        3 => TimeSpan.FromMinutes(5),
        4 => TimeSpan.FromMinutes(10),
        5 => TimeSpan.FromMinutes(20),
        6 => TimeSpan.FromMinutes(30),
        _ => TimeSpan.FromMinutes(60)
    };

    private async Task RegistrarFalla(Guid mensajeId, Guid reserva, Exception ex, CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        var actual = await db.Outbox.AsNoTracking()
            .Where(o => o.Id == mensajeId && o.ReservaId == reserva)
            .Select(o => new { o.Intentos, o.TipoEvento })
            .SingleOrDefaultAsync(ct);
        if (actual is null) return;

        var intentos = actual.Intentos + 1;
        var retraso = RetrasoDeReintento(intentos);
        DateTimeOffset? proximoIntento = retraso > TimeSpan.Zero ? DateTimeOffset.UtcNow + retraso : null;
        var error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
        var cambios = await db.Outbox.Where(o => o.Id == mensajeId && o.ReservaId == reserva)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.ReservaId, (Guid?)null)
                .SetProperty(o => o.ReservadoHasta, proximoIntento)
                .SetProperty(o => o.Intentos, intentos)
                .SetProperty(o => o.UltimoError, error), ct);
        if (cambios == 0) return;

        if (intentos >= MaximoDeIntentos)
            _logger.LogError(ex,
                "El mensaje {MensajeId} ({TipoEvento}) alcanzó el máximo de {MaxIntentos} intentos y requiere intervención manual.",
                mensajeId, actual.TipoEvento, MaximoDeIntentos);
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
