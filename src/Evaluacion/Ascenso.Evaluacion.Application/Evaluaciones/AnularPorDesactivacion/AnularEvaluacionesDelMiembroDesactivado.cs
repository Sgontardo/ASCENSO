using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Evaluaciones.AnularPorDesactivacion;

/// <summary>
/// Reacciona a <see cref="MiembroDesactivadoDelComite"/>: anula las evaluaciones Asignadas o En borrador
/// del miembro en el programa de ese comité (HU-14 FA-3, CA-14.4, RD-39). Las Enviadas se conservan.
/// <para>
/// Lo invoca el despachador del outbox, en su propia transacción (consistencia eventual). Es idempotente:
/// un evento entregado dos veces se procesa una sola vez.
/// </para>
/// </summary>
public sealed class AnularEvaluacionesDelMiembroDesactivado : IManejadorDeEvento<MiembroDesactivadoDelComite>
{
    public const string Nombre = nameof(AnularEvaluacionesDelMiembroDesactivado);

    private readonly IEvaluacionRepository _evaluaciones;
    private readonly IRegistroDeEventosProcesados _procesados;
    private readonly IReloj _reloj;

    public AnularEvaluacionesDelMiembroDesactivado(
        IEvaluacionRepository evaluaciones, IRegistroDeEventosProcesados procesados, IReloj reloj)
    {
        _evaluaciones = evaluaciones;
        _procesados = procesados;
        _reloj = reloj;
    }

    public async Task<Result> Manejar(MiembroDesactivadoDelComite evento, CancellationToken ct = default)
    {
        if (await _procesados.YaFueProcesado(evento.EventoId, Nombre, ct))
            return Result.Exito();

        var pendientes = await _evaluaciones.ObtenerPendientesDelMiembro(evento.UsuarioId, evento.ProgramaId, ct);
        var ahora = _reloj.Ahora;

        // Si entre la consulta y ahora alguna fue Enviada, su transición falla y se conserva tal cual (CA-14.4).
        foreach (var evaluacion in pendientes)
            evaluacion.AnularPorDesactivacionDelMiembro(ahora);

        await _procesados.MarcarProcesado(evento.EventoId, Nombre, ct);
        return Result.Exito();
    }
}
