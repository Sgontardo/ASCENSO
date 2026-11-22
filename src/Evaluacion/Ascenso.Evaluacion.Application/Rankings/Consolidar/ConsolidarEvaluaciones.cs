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
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly ICondicionesDelPrograma _condicionesDelPrograma;
    private readonly ILecturaDeRevision _lecturaDeRevision;
    private readonly IRankingRepository _rankings;
    private readonly ServicioDeConsolidacion _servicioDeConsolidacion;
    private readonly PoliticaDeLineaDeCorte _politicaDeLineaDeCorte;
    private readonly IReloj _reloj;

    public ConsolidarEvaluacionesHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICicloDeEvaluacionRepository ciclos,
        ICatalogoDePostulaciones postulaciones,
        ICondicionesDelPrograma condicionesDelPrograma,
        ILecturaDeRevision lecturaDeRevision,
        IRankingRepository rankings,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        IReloj reloj)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _ciclos = ciclos;
        _postulaciones = postulaciones;
        _condicionesDelPrograma = condicionesDelPrograma;
        _lecturaDeRevision = lecturaDeRevision;
        _rankings = rankings;
        _servicioDeConsolidacion = servicioDeConsolidacion;
        _politicaDeLineaDeCorte = politicaDeLineaDeCorte;
        _reloj = reloj;
    }

    public async Task<Result<RankingDto>> Handle(ConsolidarEvaluaciones c, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(c.CicloId, c.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var cicloId = cicloDePostulacion.Valor.CicloId;
        var programaId = cicloDePostulacion.Valor.ProgramaId;

        // RD-86: consultar Área 1 y Área 3 ANTES de tomar el bloqueo exclusivo del ciclo.
        var enEvaluacion = (await _postulaciones.ObtenerEnEvaluacion(cicloId, ct))
            .Where(p => p.CicloId == cicloId)
            .ToList();

        var condicionesExt = await _condicionesDelPrograma.ObtenerDelCiclo(
            programaId, cicloId, enEvaluacion.Select(p => p.PostulacionId).ToList(), ct);
        if (condicionesExt.EsFallo)
            return condicionesExt.Error;

        var ciclo = await _ciclos.ObtenerParaModificar(cicloId, ct);
        if (ciclo is null)
            return RankingErrors.RevisionNoCerrada;

        var evaluaciones = await _lecturaDeRevision.EvaluacionesDelCiclo(cicloId, ct);
        var porPostulacion = evaluaciones
            .Where(e => e.Estado == EstadoEvaluacion.Enviada && e.Puntaje is not null)
            .ToLookup(e => e.PostulacionId);

        var entradas = new List<PostulacionAConsolidar>(enEvaluacion.Count);
        foreach (var p in enEvaluacion)
        {
            if (!condicionesExt.Valor.MontosEstimados.TryGetValue(p.PostulacionId, out var monto))
                return RankingErrors.CondicionesNoDisponibles($"Falta el monto estimado para la postulación {p.PostulacionId}.");

            var puntajes = porPostulacion[p.PostulacionId]
                .Select(e => Puntaje.Crear(e.Puntaje!.Value).Valor)
                .ToList();

            entradas.Add(new PostulacionAConsolidar(
                p.PostulacionId, p.PostulanteId, p.NombreDelPostulante, p.RecibidaEn, monto, puntajes));
        }

        var condiciones = new CondicionesDeOtorgamiento(
            condicionesExt.Valor.CupoDelCiclo, condicionesExt.Valor.PresupuestoDisponible);

        var existente = await _rankings.ObtenerDelCiclo(cicloId, ct);
        if (existente is null)
        {
            var creado = Ranking.Consolidar(
                ciclo, entradas, condiciones, _servicioDeConsolidacion, _politicaDeLineaDeCorte, _reloj.Ahora);
            if (creado.EsFallo)
                return creado.Error;

            _rankings.Agregar(creado.Valor);
            return RankingDto.Desde(creado.Valor);
        }

        var recalculado = existente.Recalcular(
            ciclo, entradas, condiciones, _servicioDeConsolidacion, _politicaDeLineaDeCorte, _reloj.Ahora);
        if (recalculado.EsFallo)
            return recalculado.Error;

        return RankingDto.Desde(existente);
    }
}
