using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Renovaciones;

public sealed class IntentosDeReserva(GestionDeBecasDbContext db) : IIntentosDeReserva
{
    internal IQueryable<RenovacionFila> Pendientes(DateTimeOffset ahora) =>
        db.Renovaciones.Where(r => r.ResultadoDeReserva == "ReservaSolicitada" && r.Estado == "PendienteDeEvaluacion"
            && r.OperacionDeReservaId != null && r.OperacionDeLiberacionId == null && r.ProximoIntentoEn <= ahora &&
            (r.ReservaEnProcesoHasta == null || r.ReservaEnProcesoHasta <= ahora));

    public async Task<IntentoDeReserva?> ReclamarAsync(Guid id, DateTimeOffset ahora, CancellationToken ct)
    {
        // Una sola sentencia reclama el trabajo. El vencimiento permite recuperarlo después de una caída.
        var filas = await Pendientes(ahora).Where(r => r.Id == id).ExecuteUpdateAsync(u => u
            .SetProperty(r => r.ReservaEnProcesoHasta, ahora.AddMinutes(3))
            .SetProperty(r => r.IntentosDeReserva, r => r.IntentosDeReserva + 1), ct);
        if (filas == 0) return null;
        return await (from r in db.Renovaciones
                      join b in db.Becas on r.BecaId equals b.Id
                      where r.Id == id
                      select new IntentoDeReserva(b.ProgramaId, b.Id, id, r.OperacionDeReservaId!.Value, r.PeriodoAcademicoId, r.Monto!.Value,
                          r.IntentosDeReserva, (b.Estado == "Activa" || b.Estado == "Renovada") &&
                          b.PeriodoAcademicoId != r.PeriodoAcademicoId)).SingleAsync(ct);
    }

    public Task<bool> VigenteAsync(IntentoDeReserva i, CancellationToken ct) =>
        db.Renovaciones.AnyAsync(r => r.Id == i.OrigenId && r.OperacionDeReservaId == i.OperacionId &&
            r.IntentosDeReserva == i.Numero && r.OperacionDeLiberacionId == null,ct);

    public Task InformarAsync(IntentoDeReserva i, decimal disponible, DateTimeOffset ahora, CancellationToken ct) =>
        db.Renovaciones.Where(r => r.Id == i.OrigenId && r.OperacionDeReservaId == i.OperacionId && r.IntentosDeReserva == i.Numero)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.UltimoDisponibleInformado,disponible)
                .SetProperty(r => r.DisponibleConsultadoEn,ahora),ct);

    public Task AplazarAsync(IntentoDeReserva i, string error, DateTimeOffset? siguiente, CancellationToken ct) =>
        db.Renovaciones.Where(r => r.Id == i.OrigenId && r.OperacionDeReservaId == i.OperacionId && r.IntentosDeReserva == i.Numero &&
            r.ResultadoDeReserva == "ReservaSolicitada").ExecuteUpdateAsync(u => u
                .SetProperty(r => r.UltimoErrorDeReserva, error)
                .SetProperty(r => r.ReservaEnProcesoHasta, (DateTimeOffset?)null)
                .SetProperty(r => r.ProximoIntentoEn, siguiente), ct);
}

public sealed class RecuperarReservasDeRenovacion(IntentosDeReserva intentos, GestionarReservaDeRenovacion gestor, IReloj reloj)
{
    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public async Task EjecutarAsync(CancellationToken ct)
    {
        var ids = await intentos.Pendientes(reloj.Ahora).OrderBy(r => r.ProximoIntentoEn)
            .Select(r => r.Id).Take(50).ToListAsync(ct);
        foreach (var id in ids) await gestor.EjecutarAsync(id, ct);
    }
}
