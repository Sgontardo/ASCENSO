using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed class ProcesadorDeSuspensiones(IRepositorioDeSuspensiones repositorio, IConciliadorDePagos conciliador,
    IBecasParaPagosRepository becas, IEventosProcesados procesados)
{
    private const string Manejador = "beca-suspendida";

    internal Task BloquearAsync(BecaId becaId, CancellationToken ct) => repositorio.BloquearAsync(becaId, ct);

    internal async Task<Result> RecibirAsync(AplicarSuspensionDeBeca evento, CancellationToken ct)
    {
        var datos = evento.Suspension;
        if (evento.EventoId == Guid.Empty || evento.BecaId.Valor == Guid.Empty || evento.Instante == default
            || evento.VersionFinancieraAnterior < 1 || evento.VersionDeEstado <= evento.VersionFinancieraAnterior
            || datos is null || datos.SuspensionId == Guid.Empty || string.IsNullOrWhiteSpace(datos.Tipo)
            || string.IsNullOrWhiteSpace(datos.Motivo) || string.IsNullOrWhiteSpace(datos.AccionEsperada)
            || datos.RevisionIndefinida == datos.FechaDeRevision.HasValue)
            return Error.Validacion("La suspensión no contiene los datos obligatorios.");

        await BloquearAsync(evento.BecaId, ct);
        if (await procesados.YaProcesadoAsync(Manejador, evento.EventoId, ct))
            return Result.Exito();
        await repositorio.ConservarAsync(evento, ct);
        return await RevisarPendientesAsync(evento.BecaId, ct);
    }

    internal async Task<bool> HaySuspensionAnteriorPendienteAsync(BecaId becaId, long version, CancellationToken ct) =>
        (await repositorio.PendientesAsync(becaId, ct)).Any(e => e.VersionDeEstado <= version);

    internal async Task<Result> RevisarPendientesAsync(BecaId becaId, CancellationToken ct)
    {
        var pendientes = await repositorio.PendientesAsync(becaId, ct);
        if (pendientes.Count == 0)
            return Result.Exito();
        var replica = await becas.ObtenerAsync(becaId, ct);
        if (replica?.Estado is EstadoDeLaBeca.Revocada or EstadoDeLaBeca.Concluida)
        {
            foreach (var pendiente in pendientes)
            {
                await procesados.MarcarAsync(Manejador, pendiente.EventoId, ct);
                await repositorio.RetirarAsync(pendiente.EventoId, ct);
            }
            return Result.Exito();
        }
        if (replica?.VersionFinanciera is null)
            return Result.Exito();

        foreach (var evento in pendientes.OrderBy(e => e.VersionDeEstado))
        {
            if (evento.VersionDeEstado > replica.VersionFinanciera)
            {
                if (evento.VersionFinancieraAnterior != replica.VersionFinanciera)
                    continue;
                var detenciones = new List<DetencionFinanciera>();
                foreach (var calendario in await repositorio.CalendariosConBloqueoAsync(becaId, ct))
                {
                    detenciones.AddRange(calendario.Desembolsos.Where(d => d.Estado == EstadoDesembolso.Programado)
                        .Select(d => new DetencionFinanciera(calendario.Id.Valor, d.Id.Valor, d.FechaProgramada,
                            d.Monto.Monto, d.Monto.Moneda)));
                    calendario.DetenerProgramados(evento.Instante);
                    await repositorio.GuardarAsync(calendario, ct);
                }
                if (detenciones.Count > 0)
                    repositorio.EncolarResumen(new(evento.Suspension.SuspensionId, becaId.Valor, replica.ProgramaId,
                        detenciones), evento.Instante);
                var conciliacion = await conciliador.ConciliarAsync(becaId, EstadoDeBecaParaCalendario.Suspendida, evento.Instante, ct);
                if (conciliacion.EsFallo)
                    return conciliacion.Error;
                replica = replica with
                {
                    Estado = EstadoDeLaBeca.Suspendida,
                    VersionDeEstado = evento.VersionDeEstado,
                    VersionFinanciera = evento.VersionDeEstado,
                    ActualizadaEn = evento.Instante,
                    Suspension = evento.Suspension
                };
                await becas.ActualizarAsync(replica, ct);
            }
            await procesados.MarcarAsync(Manejador, evento.EventoId, ct);
            await repositorio.RetirarAsync(evento.EventoId, ct);
        }
        return Result.Exito();
    }
}
