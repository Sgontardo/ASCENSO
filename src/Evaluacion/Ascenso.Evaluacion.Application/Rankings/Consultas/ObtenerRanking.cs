using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Consultas;

/// <summary>Consulta el ranking actual del ciclo (Preliminar o Emitido, HU-20 paso 7, RD-46).</summary>
public sealed record ObtenerRanking(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<RankingDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerRankingHandler : IRequestHandler<ObtenerRanking, Result<RankingDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ILecturaDeRanking _lectura;

    public ObtenerRankingHandler(ICatalogoDeCiclos catalogoDeCiclos, ILecturaDeRanking lectura)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _lectura = lectura;
    }

    public async Task<Result<RankingDto>> Handle(ObtenerRanking q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var ranking = await _lectura.Obtener(cicloDePostulacion.Valor.CicloId, ct);
        return ranking is null ? RankingErrors.NoEncontrado : ranking;
    }
}
