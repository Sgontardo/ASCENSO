using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class RepositorioDeSuspensiones(DesembolsosDbContext db, CalendarioDesembolsosRepository calendarios)
    : IRepositorioDeSuspensiones
{
    public Task BloquearAsync(BecaId id, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(hashtextextended({id.Valor.ToString()}, 45))", ct);

    public Task<IReadOnlyList<CalendarioDeDesembolsos>> CalendariosConBloqueoAsync(BecaId id, CancellationToken ct) =>
        calendarios.BloquearPorBecaAsync(id, ct);

    public Task GuardarAsync(CalendarioDeDesembolsos calendario, CancellationToken ct) =>
        calendarios.ActualizarAsync(calendario, ct);

    public void EncolarResumen(DesembolsosDetenidosPorSuspension resumen, DateTimeOffset instante) =>
        db.Outbox.Add(new OutboxFila
        {
            Id = Guid.NewGuid(), TipoEvento = nameof(DesembolsosDetenidosPorSuspension), CreadoEn = instante.ToUniversalTime(),
            PayloadJson = JsonSerializer.Serialize(resumen, Mensajeria.OpcionesDeMensajeria.Json)
        });

    public void EncolarCancelaciones(DesembolsosCanceladosPorFinDeBeca resumen, DateTimeOffset instante) =>
        db.Outbox.Add(new OutboxFila
        {
            Id = Guid.NewGuid(), TipoEvento = nameof(DesembolsosCanceladosPorFinDeBeca), CreadoEn = instante.ToUniversalTime(),
            PayloadJson = JsonSerializer.Serialize(resumen, Mensajeria.OpcionesDeMensajeria.Json)
        });

    public void EncolarReanudaciones(DesembolsosReanudadosPorReactivacion resumen, DateTimeOffset instante) =>
        db.Outbox.Add(new OutboxFila
        {
            Id = Guid.NewGuid(), TipoEvento = nameof(DesembolsosReanudadosPorReactivacion), CreadoEn = instante.ToUniversalTime(),
            PayloadJson = JsonSerializer.Serialize(resumen, Mensajeria.OpcionesDeMensajeria.Json)
        });

    public async Task ConservarAsync(AplicarSuspensionDeBeca evento, CancellationToken ct)
    {
        var contenido = JsonSerializer.Serialize(evento, Mensajeria.OpcionesDeMensajeria.Json);
        var tabla = db.Set<SuspensionPendienteFila>();
        var fila = await tabla.FindAsync([evento.EventoId], ct);
        if (fila is null)
        {
            tabla.Add(new SuspensionPendienteFila { EventoId = evento.EventoId, BecaId = evento.BecaId.Valor,
                VersionDeEstado = evento.VersionDeEstado, Contenido = contenido,
                Diagnostico = await db.BecasParaPagos.AnyAsync(b => b.BecaId == evento.BecaId.Valor
                    && b.VersionFinanciera != null, ct) ? "HU45.PredecesorPendiente" : "HU45.BaseFinancieraSinEvidencia" });
            await db.SaveChangesAsync(ct);
        }
        else if (fila.Contenido != contenido)
            throw new ErrorDeNegocioException(Error.Conflicto("HU45.EventoIdConContenidoDistinto"));
    }

    public async Task<IReadOnlyList<AplicarSuspensionDeBeca>> PendientesAsync(BecaId id, CancellationToken ct)
    {
        var filas = await db.Set<SuspensionPendienteFila>().Where(x => x.BecaId == id.Valor).ToListAsync(ct);
        return filas.Where(x => db.Entry(x).State != EntityState.Deleted).Select(x => JsonSerializer.Deserialize<AplicarSuspensionDeBeca>(x.Contenido, Mensajeria.OpcionesDeMensajeria.Json)!).ToList();
    }

    public async Task RetirarAsync(Guid id, CancellationToken ct)
    {
        var tabla = db.Set<SuspensionPendienteFila>();
        var fila = await tabla.FindAsync([id], ct);
        if (fila != null) tabla.Remove(fila);
    }
}
