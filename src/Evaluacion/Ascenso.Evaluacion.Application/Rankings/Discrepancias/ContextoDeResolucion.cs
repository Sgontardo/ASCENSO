using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Rankings.Discrepancias;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Carga común de los comandos de resolución (HU-22 RD-93): consulta el ciclo del programa y la postulación del
/// Área 1 y el conflicto del Coordinador con el postulante ANTES de bloquear; después toma el ciclo con
/// <c>FOR UPDATE</c>, el ranking y las evaluaciones de la postulación. Así la consulta externa no retiene bloqueos y
/// las dos vías se serializan por ciclo.
/// </summary>
internal sealed class ContextoDeResolucion
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly IConflictosDelCoordinador _conflictos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IRankingRepository _rankings;
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly IUsuarioActual _usuario;

    public ContextoDeResolucion(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICatalogoDePostulaciones postulaciones,
        IConflictosDelCoordinador conflictos,
        ICicloDeEvaluacionRepository ciclos,
        IRankingRepository rankings,
        IEvaluacionRepository evaluaciones,
        IUsuarioActual usuario)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _postulaciones = postulaciones;
        _conflictos = conflictos;
        _ciclos = ciclos;
        _rankings = rankings;
        _evaluaciones = evaluaciones;
        _usuario = usuario;
    }

    /// <summary>El Coordinador que decide, tomado del JWT; esta HU solo construye ese rol.</summary>
    public Decisor Decisor => new(_usuario.Id, RolDecisor.Coordinador);

    public async Task<Result<Cargado>> Cargar(
        Guid programaId, Guid cicloId, Guid postulacionId, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(cicloId, programaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var idPostulacion = new PostulacionId(postulacionId);
        var postulacion = (await _postulaciones.ObtenerEnEvaluacion(cicloDePostulacion.Valor.CicloId, ct))
            .FirstOrDefault(p => p.PostulacionId == idPostulacion);
        if (postulacion is null)
            return RankingErrors.PostulacionNoEncontrada;

        // Consulta externa antes del bloqueo (RD-86, RD-93): un fallo o un conflicto niega la operación.
        var conflictos = await _conflictos.Obtener(_usuario.Id, postulacion.PostulanteId, ct);
        if (conflictos.EsFallo)
            return conflictos.Error;

        var ciclo = await _ciclos.ObtenerParaModificar(cicloDePostulacion.Valor.CicloId, ct);
        if (ciclo is null)
            return RankingErrors.NoEncontrado;

        var ranking = await _rankings.ObtenerDelCiclo(ciclo.Id, ct);
        if (ranking is null)
            return RankingErrors.NoEncontrado;

        var evaluaciones = await _evaluaciones.ObtenerDeLasPostulaciones([idPostulacion], ct);
        return new Cargado(ciclo, ranking, postulacion, conflictos.Valor, evaluaciones);
    }

    public sealed record Cargado(
        CicloDeEvaluacion Ciclo,
        Ranking Ranking,
        PostulacionEnEvaluacion Postulacion,
        ConflictosDelDecisor Conflictos,
        IReadOnlyList<Evaluacion> Evaluaciones);
}
