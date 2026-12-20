using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

public interface IEntregasDeOutbox
{
    Task<bool> YaCompletadoAsync(Guid outboxId, string destino, CancellationToken ct);
    Task RegistrarEntregaAsync(Guid outboxId, string destino, CancellationToken ct);
    Task RegistrarRechazoPermanenteAsync(Guid outboxId, string destino, string error, CancellationToken ct);
    Task RegistrarFallaAsync(Guid outboxId, string destino, string error, CancellationToken ct);
}

/// <summary>
/// Persiste cada entrega en un scope propio para que un destino exitoso sobreviva aunque otro destino falle
/// y el despachador revierta la transacción general del mensaje.
/// </summary>
public sealed class EntregasDeOutboxRepository(IServiceScopeFactory scopes) : IEntregasDeOutbox
{
    public async Task<bool> YaCompletadoAsync(Guid outboxId, string destino, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        var estado = await db.OutboxEntregas.AsNoTracking()
            .Where(e => e.OutboxId == outboxId && e.Destino == destino)
            .Select(e => e.Estado)
            .SingleOrDefaultAsync(ct);
        return estado is OutboxEntregaFila.EstadoEntregado or OutboxEntregaFila.EstadoRechazado;
    }

    public Task RegistrarEntregaAsync(Guid outboxId, string destino, CancellationToken ct) =>
        GuardarAsync(outboxId, destino, OutboxEntregaFila.EstadoEntregado, null, ct);

    public Task RegistrarRechazoPermanenteAsync(Guid outboxId, string destino, string error, CancellationToken ct) =>
        GuardarAsync(outboxId, destino, OutboxEntregaFila.EstadoRechazado, error, ct);

    public Task RegistrarFallaAsync(Guid outboxId, string destino, string error, CancellationToken ct) =>
        GuardarAsync(outboxId, destino, OutboxEntregaFila.EstadoPendiente, error, ct);

    private async Task GuardarAsync(Guid outboxId, string destino, string estado, string? error, CancellationToken ct)
    {
        for (var intento = 0; intento < 2; intento++)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
            var ahora = scope.ServiceProvider.GetRequiredService<IReloj>().Ahora;
            var truncado = error is { Length: > 2000 } ? error[..2000] : error;

            var fila = await db.OutboxEntregas
                .SingleOrDefaultAsync(e => e.OutboxId == outboxId && e.Destino == destino, ct);

            if (fila is null)
            {
                fila = new OutboxEntregaFila
                {
                    OutboxId = outboxId,
                    Destino = destino,
                    Estado = estado,
                    Intentos = 1,
                    UltimoError = truncado,
                    EntregadoEn = estado == OutboxEntregaFila.EstadoEntregado ? ahora : null,
                    ActualizadoEn = ahora
                };
                db.OutboxEntregas.Add(fila);
            }
            else
            {
                fila.Estado = estado;
                fila.Intentos++;
                fila.UltimoError = truncado;
                fila.ActualizadoEn = ahora;
                if (estado == OutboxEntregaFila.EstadoEntregado)
                    fila.EntregadoEn ??= ahora;
            }

            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException ex) when (intento == 0 && ErroresDePersistencia.EsClaveDuplicada(ex))
            {
                // Otro worker insertó la fila en paralelo; reintentar como actualización.
            }
        }
    }
}
