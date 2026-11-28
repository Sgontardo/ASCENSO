using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Vencimiento;

/// <summary>
/// Proceso programado (Hangfire, actor Sistema): avisa una sola vez al Coordinador de cada evaluación adicional
/// vencida sin enviar, sin cambiar su estado ni reabrir la revisión ni tocar el ranking (HU-22 FA-4, RF-26, RD-94).
/// </summary>
public sealed record AlertarEvaluacionesAdicionalesVencidas() : IRequest<Result<int>>, IComando;

public sealed class AlertarEvaluacionesAdicionalesVencidasHandler
    : IRequestHandler<AlertarEvaluacionesAdicionalesVencidas, Result<int>>
{
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly IReloj _reloj;

    public AlertarEvaluacionesAdicionalesVencidasHandler(IEvaluacionRepository evaluaciones, IReloj reloj)
    {
        _evaluaciones = evaluaciones;
        _reloj = reloj;
    }

    public async Task<Result<int>> Handle(AlertarEvaluacionesAdicionalesVencidas _, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var vencidas = await _evaluaciones.AdicionalesVencidasSinAlerta(ahora, ct);

        var alertas = 0;
        foreach (var adicional in vencidas)
        {
            var antes = adicional.VencimientoNotificadoEn;
            adicional.RegistrarVencimientoAdicional(ahora);
            if (antes is null && adicional.VencimientoNotificadoEn is not null)
                alertas++;
        }

        return alertas;
    }
}
