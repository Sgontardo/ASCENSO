using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Consultas;

/// <summary>
/// Consulta el ranking actual del ciclo (Preliminar o Emitido, HU-20 paso 7, RD-46). La Jefatura activa del comité
/// también puede consultarlo, pero no consolidar ni emitir (HU-23 CA-23.5, RD-99).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EmitirRanking, PermisosDeEvaluacion.ResolverCasosLimite,
    PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record ObtenerRanking(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<RankingDto>>, IConsulta;

public sealed class ObtenerRankingHandler : IRequestHandler<ObtenerRanking, Result<RankingDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ILecturaDeRanking _lectura;
    private readonly ResolutorDeDecisor _decisores;

    public ObtenerRankingHandler(
        ICatalogoDeCiclos catalogoDeCiclos, ILecturaDeRanking lectura, ResolutorDeDecisor decisores)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _lectura = lectura;
        _decisores = decisores;
    }

    public async Task<Result<RankingDto>> Handle(ObtenerRanking q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var decisor = await _decisores.Desde(new ProgramaId(q.ProgramaId), ct); // RD-99
        if (decisor.EsFallo)
            return decisor.Error;

        var ranking = await _lectura.Obtener(cicloDePostulacion.Valor.CicloId, ct);
        return ranking is null ? RankingErrors.NoEncontrado : ranking;
    }
}
