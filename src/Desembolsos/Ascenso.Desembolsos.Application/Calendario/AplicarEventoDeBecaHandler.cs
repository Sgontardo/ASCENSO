using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed class AplicarEventoDeBecaHandler : IRequestHandler<AplicarEventoDeBeca, Result>, IRequestHandler<AplicarSuspensionDeBeca, Result>
{
    private readonly IBecasParaPagosRepository _becas;
    private readonly IBecaOtorgadaPort _respaldo;
    private readonly IEventosProcesados _procesados;
    private readonly IReloj _reloj;
    private readonly ProcesadorDeSuspensiones? _suspensiones;

    public AplicarEventoDeBecaHandler(
        IBecasParaPagosRepository becas, IBecaOtorgadaPort respaldo, IEventosProcesados procesados, IReloj reloj,
        ProcesadorDeSuspensiones? suspensiones = null)
    {
        _becas = becas;
        _respaldo = respaldo;
        _procesados = procesados;
        _reloj = reloj;
        _suspensiones = suspensiones;
    }

    public Task<Result> Handle(AplicarSuspensionDeBeca cmd, CancellationToken ct) =>
        _suspensiones?.RecibirAsync(cmd, ct)
        ?? Task.FromResult<Result>(Error.Conflicto("El consumidor de suspensiones aún no está disponible."));

    public async Task<Result> Handle(AplicarEventoDeBeca cmd, CancellationToken ct)
    {
        if (cmd.EventoId == Guid.Empty || cmd.BecaId == Guid.Empty)
            return Error.Validacion("El evento debe traer su identificador y el de la beca.");
        if (cmd.Tipo == TipoDeEventoDeBeca.Otorgada
            && (cmd.BecarioId is null || cmd.BecarioId == Guid.Empty
                || cmd.ProgramaId is null || cmd.ProgramaId == Guid.Empty))
            return Error.Validacion("BecaOtorgada debe traer el becario y el programa.");

        if (_suspensiones is not null)
            await _suspensiones.BloquearAsync(new BecaId(cmd.BecaId), ct);
        var manejador = $"beca-{cmd.Tipo.ToString().ToLowerInvariant()}";
        if (await _procesados.YaProcesadoAsync(manejador, cmd.EventoId, ct))
            return Result.Exito();

        var periodo = PeriodoAcademico.Crear(cmd.Periodo);
        if (periodo.EsFallo)
            return periodo.Error;
        var monto = Dinero.Crear(cmd.MontoAprobadoDelPeriodo, cmd.Moneda);
        if (monto.EsFallo)
            return monto.Error;

        var becaId = new BecaId(cmd.BecaId);
        var resultado = cmd.Tipo == TipoDeEventoDeBeca.Otorgada
            ? await Otorgar(cmd, becaId, periodo.Valor, monto.Valor, ct)
            : await Avanzar(cmd, becaId, periodo.Valor, monto.Valor, ct);
        if (resultado.EsFallo)
            return resultado;

        if (_suspensiones is not null)
        {
            var pendientes = await _suspensiones.RevisarPendientesAsync(becaId, ct);
            if (pendientes.EsFallo)
                return pendientes;
        }
        await _procesados.MarcarAsync(manejador, cmd.EventoId, ct);
        return Result.Exito();
    }

    /// <summary>BecaOtorgada solo crea: si la beca ya está en la réplica, no se toca.</summary>
    private async Task<Result> Otorgar(
        AplicarEventoDeBeca cmd, BecaId becaId, PeriodoAcademico periodo, Dinero monto, CancellationToken ct)
    {
        if (await _becas.ObtenerAsync(becaId, ct) is not null)
            return Result.Exito();

        await _becas.AgregarAsync(new BecaParaPagos(
            becaId, new BecarioId(cmd.BecarioId!.Value), cmd.ProgramaId!.Value,
            cmd.UniversidadId is { } u && u != Guid.Empty ? new UniversidadId(u) : null,
            EstadoDeLaBeca.Otorgada, monto, periodo, cmd.CompromisoExigido, false,
            cmd.VersionDeEstado, _reloj.Ahora, cmd.VersionDeEstado), ct);
        return Result.Exito();
    }

    private async Task<Result> Avanzar(
        AplicarEventoDeBeca cmd, BecaId becaId, PeriodoAcademico periodo, Dinero monto, CancellationToken ct)
    {
        var actual = await _becas.ObtenerAsync(becaId, ct);
        var enReplica = actual is not null;
        actual ??= await _respaldo.ObtenerAsync(becaId, ct);

        // Sin la beca en ninguna fuente no se marca el evento: el emisor reintenta (409).
        if (actual is null)
            return Error.Conflicto("La beca aún no existe en la réplica; el evento se reintentará.");

        if (!enReplica && _suspensiones is not null && actual.Estado != EstadoDeLaBeca.Otorgada)
            return Error.Conflicto("Se necesita la base de otorgamiento antes de aplicar la transición.");
        var esFinal = actual.Estado is EstadoDeLaBeca.Revocada or EstadoDeLaBeca.Concluida;
        if (esFinal || !actual.DebeAplicar(cmd.VersionDeEstado))
        {
            if (!enReplica)
                await _becas.AgregarAsync(actual, ct);
            return Result.Exito();
        }

        if (_suspensiones is not null &&
            await _suspensiones.HaySuspensionAnteriorPendienteAsync(becaId, cmd.VersionDeEstado, ct))
            return Error.Conflicto("Existe una suspensión anterior pendiente. Reintente tras aplicar su predecesor.");

        var nueva = actual with
        {
            Estado = cmd.Tipo == TipoDeEventoDeBeca.Activada ? EstadoDeLaBeca.Activa : EstadoDeLaBeca.Renovada,
            MontoAprobadoDelPeriodo = monto,
            Periodo = periodo,
            // Activada deduce el compromiso aprobado; Renovada lo conserva.
            CompromisoAprobado = cmd.Tipo == TipoDeEventoDeBeca.Activada || actual.CompromisoAprobado,
            VersionDeEstado = cmd.VersionDeEstado,
            VersionFinanciera = cmd.VersionDeEstado,
            ActualizadaEn = _reloj.Ahora
        };

        if (enReplica)
            await _becas.ActualizarAsync(nueva, ct);
        else
            await _becas.AgregarAsync(nueva, ct);
        return Result.Exito();
    }
}
