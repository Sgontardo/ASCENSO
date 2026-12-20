using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed record RecuperarBaseFinanciera(AplicarSuspensionDeBeca Suspension, AplicarEventoDeBeca Otorgada,
    AplicarEventoDeBeca Activada) : IComando;

public sealed class RecuperarBaseFinancieraHandler(IBecasParaPagosRepository becas, ProcesadorDeSuspensiones procesador,
    IRepositorioDeSuspensiones pendientes) : IRequestHandler<RecuperarBaseFinanciera, Result>
{
    public async Task<Result> Handle(RecuperarBaseFinanciera cmd, CancellationToken ct)
    {
        var id = cmd.Suspension.BecaId;
        var o = cmd.Otorgada;
        var a = cmd.Activada;
        if (o.Tipo != TipoDeEventoDeBeca.Otorgada || o.VersionDeEstado != 1 ||
            a.Tipo != TipoDeEventoDeBeca.Activada || a.VersionDeEstado != 2 ||
            o.BecaId != id.Valor || a.BecaId != id.Valor || o.BecarioId != a.BecarioId ||
            o.ProgramaId != a.ProgramaId || a.BecarioId is null || a.BecarioId == Guid.Empty ||
            a.ProgramaId is null || a.ProgramaId == Guid.Empty || o.EventoId == a.EventoId)
            return Error.Validacion("HU45.EvidenciaDeBaseInvalida");

        var recepcion = await procesador.RecibirAsync(cmd.Suspension, ct);
        if (recepcion.EsFallo)
            return recepcion;
        if (!(await pendientes.PendientesAsync(id, ct)).Any(p => p.EventoId == cmd.Suspension.EventoId))
            return Result.Exito();
        var actual = await becas.ObtenerAsync(id, ct);
        if ((actual?.VersionFinanciera is null or 1) && cmd.Suspension.VersionFinancieraAnterior == 2)
        {
            if (actual is not null && (actual.BecarioId.Valor != a.BecarioId || actual.ProgramaId != a.ProgramaId ||
                actual.VersionDeEstado > cmd.Suspension.VersionDeEstado))
                return Error.Conflicto("HU45.BaseLocalIncompatible");
            var monto = Dinero.Crear(a.MontoAprobadoDelPeriodo, a.Moneda);
            var periodo = PeriodoAcademico.Crear(a.Periodo);
            if (monto.EsFallo) return monto.Error;
            if (periodo.EsFallo) return periodo.Error;
            var baseVerificada = new BecaParaPagos(id, new BecarioId(a.BecarioId.Value), a.ProgramaId.Value,
                a.UniversidadId is Guid u && u != Guid.Empty ? new UniversidadId(u) : null, EstadoDeLaBeca.Activa, monto.Valor,
                periodo.Valor, a.CompromisoExigido, a.CompromisoExigido, 2, cmd.Suspension.Instante, 2);
            if (actual is null) await becas.AgregarAsync(baseVerificada, ct);
            else await becas.ActualizarAsync(baseVerificada, ct);
        }
        return await procesador.RevisarPendientesAsync(id, ct);
    }
}
