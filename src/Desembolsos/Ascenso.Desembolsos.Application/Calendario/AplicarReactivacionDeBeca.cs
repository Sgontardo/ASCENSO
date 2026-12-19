using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed record AplicarReactivacionDeBeca(Guid EventoId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, string? PeriodoVigente, Guid PeriodoAcademicoId, long VersionDeEstado,
    long VersionFinancieraAnterior, DateTimeOffset Instante) : IComando;

public sealed class BecaReactivadaHandler(IRepositorioDeSuspensiones repositorio, IBecasParaPagosRepository becas,
    IEventosProcesados eventos, IConsultaDePeriodo periodos, IRevisionDeSuspensionRepository revisiones,
    IReloj reloj, TimeZoneInfo zona) : IRequestHandler<AplicarReactivacionDeBeca, Result>
{
    private const string Manejador = "beca-reactivada";

    public async Task<Result> Handle(AplicarReactivacionDeBeca e, CancellationToken ct)
    {
        var periodo = PeriodoAcademico.Crear(e.PeriodoVigente);
        if (e.EventoId == Guid.Empty || e.BecaId == Guid.Empty || e.BecarioId == Guid.Empty ||
            e.ProgramaId == Guid.Empty || e.PersonaId == Guid.Empty || e.PeriodoAcademicoId == Guid.Empty ||
            periodo.EsFallo || e.Instante == default || e.VersionFinancieraAnterior < 1 ||
            e.VersionDeEstado <= e.VersionFinancieraAnterior)
            return Error.Validacion("Contenido de reactivación incompleto.");

        var id = new BecaId(e.BecaId);
        await repositorio.BloquearAsync(id, ct);
        if (await eventos.YaProcesadoAsync(Manejador, e.EventoId, ct)) return Result.Exito();
        var b = await becas.ObtenerAsync(id, ct);
        if (b != null && (b.Estado is EstadoDeLaBeca.Revocada or EstadoDeLaBeca.Concluida ||
            e.VersionDeEstado <= b.VersionDeEstado))
            return Result.Exito();
        if (b is null || b.Estado != EstadoDeLaBeca.Suspendida || b.VersionFinanciera != e.VersionFinancieraAnterior)
            return Error.Conflicto("Pendiente de la suspensión financiera anterior.");
        if (b.BecarioId.Valor != e.BecarioId || b.ProgramaId != e.ProgramaId || periodo.Valor < b.Periodo ||
            !await periodos.CoincideAsync(e.PeriodoAcademicoId, periodo.Valor, Fecha(e.Instante), ct))
            return Error.Validacion("La identidad o el periodo de reactivación no corresponde.");

        var ahora = reloj.Ahora;
        var lista = new List<ReanudacionFinanciera>();
        foreach (var calendario in await repositorio.CalendariosConBloqueoAsync(id, ct))
        {
            var cambios = calendario.Desembolsos.Where(d => d.Estado == EstadoDesembolso.Detenido)
                .Select(d => (Pago: d, Anterior: d.FechaProgramada)).ToArray();
            if (cambios.Length == 0 || calendario.Periodo > periodo.Valor) continue;
            var resultado = calendario.ReanudarDetenidos(periodo.Valor, Fecha(ahora), ahora);
            if (resultado.EsFallo) return resultado;
            foreach (var (pago, anterior) in cambios)
                if (pago.Estado == EstadoDesembolso.Programado)
                    lista.Add(new(calendario.Id.Valor, pago.Id.Valor, anterior, pago.FechaProgramada,
                        pago.Monto.Monto, pago.Monto.Moneda));
            await repositorio.GuardarAsync(calendario, ct);
        }

        // La base de monto y periodo aprobados solo cambia con un otorgamiento o renovación.
        await becas.ActualizarAsync(b with { Estado = EstadoDeLaBeca.Activa, Suspension = null,
            VersionDeEstado = e.VersionDeEstado, VersionFinanciera = e.VersionDeEstado, ActualizadaEn = e.Instante }, ct);
        var cierre = await new ProcesarRevisionDeSuspensionHandler(revisiones, eventos).Handle(
            new ResolverRevisionesPorEstadoDeBeca(e.EventoId, e.BecaId, "BecaReactivada", e.VersionDeEstado), ct);
        if (cierre.EsFallo) return cierre;
        if (lista.Count > 0)
            repositorio.EncolarReanudaciones(new(e.EventoId, e.BecaId, e.ProgramaId, periodo.Valor.Codigo,
                e.PeriodoAcademicoId, lista), ahora);
        await eventos.MarcarAsync(Manejador, e.EventoId, ct);
        return Result.Exito();
    }

    private DateOnly Fecha(DateTimeOffset instante) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, zona).Date);
}
