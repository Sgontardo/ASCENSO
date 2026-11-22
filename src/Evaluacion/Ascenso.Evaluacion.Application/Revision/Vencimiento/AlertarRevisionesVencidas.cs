using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using MediatR;

namespace Ascenso.Evaluacion.Application.Revision.Vencimiento;

/// <summary>
/// Proceso programado (Hangfire, Sistema): busca ciclos con revisión abierta, fecha límite vencida y sin alerta
/// previa, cuenta sus evaluaciones pendientes En evaluación y registra <c>FechaLimiteDeRevisionVencida</c>
/// una sola vez por ciclo (HU-19 FA-3, RF-26, RD-78).
/// </summary>
public sealed record AlertarRevisionesVencidas() : IRequest<Result<int>>, IComando;

public sealed class AlertarRevisionesVencidasHandler : IRequestHandler<AlertarRevisionesVencidas, Result<int>>
{
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly ILecturaDeRevision _lectura;
    private readonly IReloj _reloj;

    public AlertarRevisionesVencidasHandler(
        ICicloDeEvaluacionRepository ciclos,
        ICatalogoDePostulaciones postulaciones,
        ILecturaDeRevision lectura,
        IReloj reloj)
    {
        _ciclos = ciclos;
        _postulaciones = postulaciones;
        _lectura = lectura;
        _reloj = reloj;
    }

    public async Task<Result<int>> Handle(AlertarRevisionesVencidas _, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var ciclos = await _ciclos.ConRevisionVencidaSinAlerta(ahora, ct);

        var alertas = 0;
        foreach (var ciclo in ciclos)
        {
            var idsEnEvaluacion = (await _postulaciones.ObtenerEnEvaluacion(ciclo.Id, ct))
                .Where(p => p.CicloId == ciclo.Id)
                .Select(p => p.PostulacionId)
                .ToHashSet();

            var evaluaciones = await _lectura.EvaluacionesDelCiclo(ciclo.Id, ct);
            var pendientes = evaluaciones.Count(e =>
                idsEnEvaluacion.Contains(e.PostulacionId)
                && e.Estado is EstadoEvaluacion.Asignada or EstadoEvaluacion.EnBorrador);

            var antes = ciclo.VencimientoNotificadoEn;
            ciclo.RegistrarVencimientoDeLaRevision(pendientes, ahora);
            if (antes is null && ciclo.VencimientoNotificadoEn is not null)
                alertas++;
        }

        return alertas;
    }
}
