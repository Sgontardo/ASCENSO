using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed class RelojDelSistema : IReloj
{
    public DateTimeOffset Ahora => DateTimeOffset.UtcNow;
}

public sealed class BitacoraDeAuditoria(GestionDeBecasDbContext db, IReloj reloj) : IBitacoraDeAuditoria
{
    public Task RegistrarAsync(EntradaDeBitacora entrada, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(),
            EventoId = entrada.EventoId,
            AgregadoId = entrada.AgregadoId,
            TipoDeEvento = entrada.TipoDeEvento,
            ActorId = entrada.ActorId,
            ActorRol = entrada.ActorRol,
            Justificacion = entrada.Justificacion,
            OcurridoEn = entrada.OcurridoEn.ToUniversalTime(),
            RegistradoEn = reloj.Ahora,
            Datos = entrada.DatosJson,
        });

        return Task.CompletedTask;
    }
}

public sealed class RegistroDeEventosProcesados(GestionDeBecasDbContext db) : IRegistroDeEventosProcesados
{
    public Task<bool> YaFueProcesadoAsync(Guid eventoId, string manejador, CancellationToken ct = default) =>
        db.EventosProcesados.AsNoTracking().AnyAsync(x => x.Manejador == manejador && x.EventoId == eventoId, ct);

    public Task MarcarProcesadoAsync(Guid eventoId, string manejador, DateTimeOffset procesadoEn, CancellationToken ct = default)
    {
        db.EventosProcesados.Add(new EventoProcesadoFila
        {
            Manejador = manejador,
            EventoId = eventoId,
            ProcesadoEn = procesadoEn,
        });
        return Task.CompletedTask;
    }
}

/// <summary>
/// Persiste los cambios del agregado, la bitácora inmutable y los mensajes del outbox
/// dentro de una única transacción de PostgreSQL (design.md §7).
/// </summary>
public sealed class UnidadDeTrabajo(
    GestionDeBecasDbContext db,
    IBitacoraDeAuditoria bitacora,
    TraductorDeEventosDeOutbox traductor,
    IReloj reloj)
    : IUnidadDeTrabajo, IAsyncDisposable
{
    private IDbContextTransaction? _transaccion;

    public async Task IniciarTransaccionAsync(CancellationToken ct = default)
    {
        _transaccion ??= await db.Database.BeginTransactionAsync(ct);
    }

    public async Task ConfirmarAsync(CancellationToken ct = default)
    {
        _transaccion ??= await db.Database.BeginTransactionAsync(ct);

        try
        {
            var eventos = db.ExtraerEventosDeAgregados();
            var ahora = reloj.Ahora;

            for (var indice = 0; indice < eventos.Count; indice++)
            {
                var evento = eventos[indice];
                var instanteRegistro = ahora.AddMicroseconds(indice);
                var mensaje = traductor.Traducir(evento);

                if (evento is IEventoConDecision auditado)
                {
                    await bitacora.RegistrarAsync(
                        new EntradaDeBitacora(
                            evento.EventoId,
                            auditado.AgregadoId,
                            mensaje.Tipo,
                            auditado.Decision.ActorId,
                            auditado.Decision.Rol,
                            auditado.Decision.Justificacion,
                            evento.OcurridoEn,
                            mensaje.ContenidoJson),
                        ct);
                }

                db.OutboxMensajes.Add(new OutboxMensajeFila
                {
                    Id = evento.EventoId,
                    Tipo = mensaje.Tipo,
                    Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
                    OcurridoEn = evento.OcurridoEn.ToUniversalTime(),
                    Correlacion = mensaje.Correlacion,
                    Contenido = mensaje.ContenidoJson,
                    CreadoEn = instanteRegistro,
                    ProcesadoEn = null,
                    Intentos = 0,
                });
            }

            await db.SaveChangesAsync(ct);
            await _transaccion.CommitAsync(ct);
            await LiberarTransaccionAsync();
        }
        catch
        {
            await RevertirAsync(ct);
            throw;
        }
    }

    public async Task RevertirAsync(CancellationToken ct = default)
    {
        db.LimpiarAgregados();
        db.ChangeTracker.Clear();

        if (_transaccion is not null)
        {
            try
            {
                await _transaccion.RollbackAsync(ct);
            }
            catch
            {
                // Si la conexión o transacción ya abortó, aseguramos igualmente la liberación.
            }
            finally
            {
                await LiberarTransaccionAsync();
            }
        }
    }

    public async ValueTask DisposeAsync() => await LiberarTransaccionAsync();

    private async Task LiberarTransaccionAsync()
    {
        if (_transaccion is not null)
        {
            await _transaccion.DisposeAsync();
            _transaccion = null;
        }
    }
}
