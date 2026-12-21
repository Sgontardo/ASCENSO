using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Emitir;

/// <summary>
/// Emite definitivamente el ranking Preliminar del ciclo con la vigencia de la lista de espera
/// (HU-20 pasos 8 a 10, CA-20.5 a CA-20.7, FA-2, FA-3, RD-84 a RD-86).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EmitirRanking)]
public sealed record EmitirRanking(Guid ProgramaId, Guid CicloId, DateOnly VigenciaListaDeEspera)
    : IRequest<Result<RankingEmitidoDto>>, IComando, IRequiereProgramaACargo;

public sealed class EmitirRankingValidator : AbstractValidator<EmitirRanking>
{
    public EmitirRankingValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.VigenciaListaDeEspera).NotEmpty().WithMessage("Debe indicar la fecha de vigencia de la lista de espera.");
    }
}

public sealed class EmitirRankingHandler : IRequestHandler<EmitirRanking, Result<RankingEmitidoDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IRankingRepository _rankings;
    private readonly IListaDeEsperaRepository _listasDeEspera;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;
    private readonly ICoordinacionDeEmision _coordinacion;

    public EmitirRankingHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICicloDeEvaluacionRepository ciclos,
        IRankingRepository rankings,
        IListaDeEsperaRepository listasDeEspera,
        IUsuarioActual usuario,
        IReloj reloj,
        ICoordinacionDeEmision coordinacion)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _ciclos = ciclos;
        _rankings = rankings;
        _listasDeEspera = listasDeEspera;
        _usuario = usuario;
        _reloj = reloj;
        _coordinacion = coordinacion;
    }

    public async Task<Result<RankingEmitidoDto>> Handle(EmitirRanking c, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(c.CicloId, c.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var ahora = _reloj.Ahora;
        var vigencia = VigenciaDeListaDeEspera.Crear(c.VigenciaListaDeEspera, DateOnly.FromDateTime(ahora.UtcDateTime));
        if (vigencia.EsFallo)
            return vigencia.Error;

        var cicloId = cicloDePostulacion.Valor.CicloId;

        // RD-86: serializar con consolidación/recalculo mediante FOR UPDATE sobre el ciclo.
        await _ciclos.ObtenerParaModificar(cicloId, ct);

        var ranking = await _rankings.ObtenerDelCiclo(cicloId, ct);
        if (ranking is null)
            return RankingErrors.NoEncontrado;

        var emision = ranking.Emitir(vigencia.Valor, _usuario.Id, ahora, cicloDePostulacion.Valor.PeriodoAcademicoId);
        if (emision.EsFallo)
            return emision.Error;

        // RD-102: la lista se conforma en la misma operación (y transacción) que la emisión del ranking.
        var lista = ListaDeEspera.Conformar(ranking, ahora);
        if (lista.EsFallo)
            return lista.Error;

        var reserva = await _coordinacion.ReservarAsync(c.ProgramaId, c.CicloId,
            ranking.Posiciones.Select(p => p.PostulacionId.Valor).ToArray(), ct);
        if (reserva.EsFallo)
            return reserva.Error;

        _listasDeEspera.Agregar(lista.Valor);

        return new RankingEmitidoDto(
            ranking.CicloId.Valor,
            ranking.LineaDeCorte.UltimaPosicionDentro,
            ranking.LineaDeCorte.CupoUsado,
            ranking.LineaDeCorte.PresupuestoUsado.Valor,
            ranking.Seleccionadas.Count,
            ranking.ParaListaDeEspera.Count,
            ranking.BajoPuntajeMinimo.Count,
            vigencia.Valor.Hasta,
            ranking.EmitidoEn!.Value);
    }
}
