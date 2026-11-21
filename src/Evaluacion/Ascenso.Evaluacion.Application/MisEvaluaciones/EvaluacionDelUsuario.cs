using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Application.MisEvaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Carga, para un comando del evaluador (declarar, guardar o enviar), su evaluación y el ciclo de evaluación:
/// <list type="bullet">
/// <item>la evaluación con <c>FOR UPDATE</c>: dos comandos sobre ella se serializan (HU-18 FA-5, RD-70);</item>
/// <item>solo si es del usuario actual; si no existe o es de otro, <see cref="EvaluacionErrors.NoEncontrado"/>, sin
/// distinguir los casos (RD-56);</item>
/// <item>el ciclo con <c>FOR SHARE</c>: el periodo de revisión no se cierra mientras tanto (decisión 59 de 18).</item>
/// </list>
/// Orden de bloqueo: evaluación → ciclo.
/// </summary>
internal sealed class EvaluacionDelUsuario
{
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IUsuarioActual _usuario;

    public EvaluacionDelUsuario(
        IEvaluacionRepository evaluaciones, ICicloDeEvaluacionRepository ciclos, IUsuarioActual usuario)
    {
        _evaluaciones = evaluaciones;
        _ciclos = ciclos;
        _usuario = usuario;
    }

    public async Task<Result<(Evaluacion Evaluacion, CicloDeEvaluacion? Ciclo)>> Obtener(
        Guid evaluacionId, CancellationToken ct)
    {
        var evaluacion = await _evaluaciones.ObtenerParaModificar(new EvaluacionId(evaluacionId), ct);
        if (evaluacion is null || evaluacion.EvaluadorId != _usuario.Id)
            return EvaluacionErrors.NoEncontrado;

        var ciclo = await _ciclos.ObtenerConPeriodoBloqueado(evaluacion.CicloId, ct);
        return (evaluacion, ciclo);
    }

    /// <summary>El periodo de revisión del ciclo; sin ciclo de evaluación, NoIniciado.</summary>
    public static PeriodoDeRevision PeriodoDe(CicloDeEvaluacion? ciclo) => ciclo?.Periodo ?? PeriodoDeRevision.NoIniciado();

    public static DeclaracionRegistradaDto Dto(Evaluacion evaluacion) => new(
        evaluacion.Id.Valor,
        evaluacion.Estado.ToString(),
        EstadoDeLaDeclaracion.Desde(evaluacion.Declaracion?.TieneConflicto),
        evaluacion.Declaracion?.DeclaradaEn,
        evaluacion.PuedeVerExpediente);

    public static NotasDeMiEvaluacionDto Notas(Evaluacion evaluacion) => new(
        evaluacion.Id.Valor,
        evaluacion.Estado.ToString(),
        evaluacion.Notas.Select(n => new NotaDto(n.CriterioId.Valor, n.Puntuacion, n.Comentario?.Texto)).ToList(),
        evaluacion.Puntaje?.Valor,
        evaluacion.BorradorGuardadoEn,
        evaluacion.EnviadaEn);
}
