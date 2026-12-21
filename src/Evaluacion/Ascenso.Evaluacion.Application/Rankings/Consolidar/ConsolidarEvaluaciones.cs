using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Consolidar;

/// <summary>
/// Consolida las evaluaciones del ciclo y crea o recalcula el ranking Preliminar (HU-20 pasos 1 a 7, FA-1, FA-6,
/// CA-20.1 a CA-20.4, CA-20.7, RD-81 a RD-86).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EmitirRanking)]
public sealed record ConsolidarEvaluaciones(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<RankingDto>>, IComando, IRequiereProgramaACargo;

public sealed class ConsolidarEvaluacionesValidator : AbstractValidator<ConsolidarEvaluaciones>
{
    public ConsolidarEvaluacionesValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
    }
}

public sealed class ConsolidarEvaluacionesHandler : IRequestHandler<ConsolidarEvaluaciones, Result<RankingDto>>
{
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ILecturaDeRevision _lecturaDeRevision;
    private readonly IRankingRepository _rankings;
    private readonly ServicioDeConsolidacion _servicioDeConsolidacion;
    private readonly PoliticaDeLineaDeCorte _politicaDeLineaDeCorte;
    private readonly PreparacionDeLaConsolidacion _preparacion;
    private readonly IReloj _reloj;

    public ConsolidarEvaluacionesHandler(
        ICicloDeEvaluacionRepository ciclos,
        ILecturaDeRevision lecturaDeRevision,
        IRankingRepository rankings,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        PreparacionDeLaConsolidacion preparacion,
        IReloj reloj)
    {
        _ciclos = ciclos;
        _lecturaDeRevision = lecturaDeRevision;
        _rankings = rankings;
        _servicioDeConsolidacion = servicioDeConsolidacion;
        _politicaDeLineaDeCorte = politicaDeLineaDeCorte;
        _preparacion = preparacion;
        _reloj = reloj;
    }

    public async Task<Result<RankingDto>> Handle(ConsolidarEvaluaciones c, CancellationToken ct)
    {
        // RD-86: consultar Área 1 y Área 3 ANTES de tomar el bloqueo exclusivo del ciclo.
        var datos = await _preparacion.PrepararDatos(c.ProgramaId, c.CicloId, ct);
        if (datos.EsFallo)
            return datos.Error;

        var cicloId = datos.Valor.Ciclo.CicloId;
        var ciclo = await _ciclos.ObtenerParaModificar(cicloId, ct);
        if (ciclo is null)
            return RankingErrors.RevisionNoCerrada;

        var evaluaciones = await _lecturaDeRevision.EvaluacionesDelCiclo(cicloId, ct);
        var entradas = _preparacion.ComponerEntradas(datos.Valor, evaluaciones);
        if (entradas.EsFallo)
            return entradas.Error;

        var condiciones = PreparacionDeLaConsolidacion.Condiciones(datos.Valor);

        var existente = await _rankings.ObtenerDelCiclo(cicloId, ct);
        if (existente is null)
        {
            var creado = Ranking.Consolidar(
                ciclo, entradas.Valor, condiciones, _servicioDeConsolidacion, _politicaDeLineaDeCorte, _reloj.Ahora);
            if (creado.EsFallo)
                return creado.Error;

            _rankings.Agregar(creado.Valor);
            return RankingDto.Desde(creado.Valor);
        }

        var recalculado = existente.Recalcular(
            ciclo, entradas.Valor, condiciones, _servicioDeConsolidacion, _politicaDeLineaDeCorte, _reloj.Ahora);
        if (recalculado.EsFallo)
            return recalculado.Error;

        return RankingDto.Desde(existente);
    }
}
