using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;

namespace Ascenso.Evaluacion.Application.Evaluaciones.Consultas;

/// <summary>
/// Bandeja del Coordinador: evaluaciones anuladas del programa cuyas postulaciones necesitan reasignación
/// (alerta de HU-14 FA-3; la reasignación es de la HU-16).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.ConformarComite)]
public sealed record ObtenerEvaluacionesQueRequierenReasignacion(Guid ProgramaId)
    : IRequest<Result<IReadOnlyList<EvaluacionPorReasignarDto>>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerEvaluacionesQueRequierenReasignacionHandler
    : IRequestHandler<ObtenerEvaluacionesQueRequierenReasignacion, Result<IReadOnlyList<EvaluacionPorReasignarDto>>>
{
    private readonly ILecturaDeEvaluaciones _lectura;

    public ObtenerEvaluacionesQueRequierenReasignacionHandler(ILecturaDeEvaluaciones lectura) => _lectura = lectura;

    public async Task<Result<IReadOnlyList<EvaluacionPorReasignarDto>>> Handle(
        ObtenerEvaluacionesQueRequierenReasignacion q, CancellationToken ct) =>
        Result.Exito(await _lectura.QueRequierenReasignacion(new ProgramaId(q.ProgramaId), ct));
}
