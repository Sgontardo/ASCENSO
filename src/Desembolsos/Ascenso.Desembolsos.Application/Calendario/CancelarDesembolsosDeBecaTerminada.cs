using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed record FinDeBeca(Guid EventoId, Guid BecaId, Guid BecarioId, Guid ProgramaId,
    long VersionDeEstado, long VersionFinancieraAnterior, DateTimeOffset Instante);

public sealed class CancelarDesembolsosDeBecaTerminada(IRepositorioDeSuspensiones repo,
    IBecasParaPagosRepository becas, IEventosProcesados eventos, IConciliadorDePagos conciliador,
    IRevisionDeSuspensionRepository revisiones)
{
    private const string Manejador = "fin-de-beca";

    internal async Task<Result> AplicarAsync(FinDeBeca e, CausaDeCancelacion causa, CancellationToken ct)
    {
        if (e.EventoId == Guid.Empty || e.BecaId == Guid.Empty || e.BecarioId == Guid.Empty ||
            e.ProgramaId == Guid.Empty || e.Instante == default || e.VersionFinancieraAnterior < 1 ||
            e.VersionDeEstado <= e.VersionFinancieraAnterior)
            return Error.Validacion("Datos de cierre de beca incompletos.");

        var id = new BecaId(e.BecaId);
        await repo.BloquearAsync(id, ct);
        if (await eventos.YaProcesadoAsync(Manejador, e.EventoId, ct)) return Result.Exito();
        var b = await becas.ObtenerAsync(id, ct);
        if (b is null) return Error.Conflicto("Pendiente del otorgamiento de la beca.");
        if (b.Estado is EstadoDeLaBeca.Revocada or EstadoDeLaBeca.Concluida || !b.DebeAplicar(e.VersionDeEstado))
            return Result.Exito();
        if (b.BecarioId.Valor != e.BecarioId || b.ProgramaId != e.ProgramaId)
            return Error.Validacion("El cierre no corresponde al becario y programa de la réplica.");
        if (b.VersionFinanciera != e.VersionFinancieraAnterior)
            return Error.Conflicto("Pendiente del cambio financiero anterior al cierre.");

        var estado = causa == CausaDeCancelacion.Revocacion ? EstadoDeLaBeca.Revocada : EstadoDeLaBeca.Concluida;
        var lista = new List<CancelacionFinanciera>();
        foreach (var calendario in await repo.CalendariosConBloqueoAsync(id, ct))
        {
            var resultado = calendario.CancelarPendientesPorFinDeBeca(causa, e.Instante);
            if (resultado.EsFallo) return resultado;
            var cambios = calendario.EventosPendientes.OfType<DesembolsoCancelado>().ToArray();
            if (cambios.Length == 0) continue;
            lista.AddRange(cambios.Select(c => new CancelacionFinanciera(calendario.Id.Valor, c.DesembolsoId.Valor,
                calendario.Periodo.Codigo, c.Monto, c.Moneda)));
            await repo.GuardarAsync(calendario, ct);
        }

        await becas.ActualizarAsync(b with { Estado = estado, Suspension = null, VersionDeEstado = e.VersionDeEstado,
            VersionFinanciera = e.VersionDeEstado, ActualizadaEn = e.Instante }, ct);
        foreach (var pendiente in await repo.PendientesAsync(id, ct))
            await repo.RetirarAsync(pendiente.EventoId, ct);

        var cierre = await new ProcesarRevisionDeSuspensionHandler(revisiones, eventos).Handle(
            new ResolverRevisionesPorEstadoDeBeca(e.EventoId, e.BecaId, $"Beca{estado}", e.VersionDeEstado), ct);
        if (cierre.EsFallo) return cierre;
        var conciliacion = await conciliador.ConciliarAsync(id, estado.ACalendario(), e.Instante, ct);
        if (conciliacion.EsFallo) return conciliacion.Error;
        if (lista.Count > 0)
            repo.EncolarCancelaciones(new(e.EventoId, e.BecaId, e.ProgramaId, causa.ToString(), lista), e.Instante);
        await eventos.MarcarAsync(Manejador, e.EventoId, ct);
        return Result.Exito();
    }
}
