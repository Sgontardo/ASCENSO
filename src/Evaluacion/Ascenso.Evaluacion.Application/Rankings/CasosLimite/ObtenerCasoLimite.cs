using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.CasosLimite;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Consulta el detalle de un caso límite del ranking Preliminar (HU-23 paso 2, CA-23.1, FA-1, FA-4, RD-100).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.ResolverCasosLimite, PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record ObtenerCasoLimite(Guid ProgramaId, Guid CicloId, Guid CasoLimiteId)
    : IRequest<Result<CasoLimiteDetalleDto>>, IConsulta;

public sealed class ObtenerCasoLimiteValidator : AbstractValidator<ObtenerCasoLimite>
{
    public ObtenerCasoLimiteValidator()
    {
        RuleFor(q => q.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(q => q.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(q => q.CasoLimiteId).NotEmpty().WithMessage("Debe indicar el caso límite.");
    }
}

/// <summary>
/// Carga el ranking y el caso límite, resuelve el decisor (Coordinador responsable o Jefatura activa) y verifica
/// conflictos antes de revelar puntajes o evaluaciones (FA-4).
/// </summary>
public sealed class ObtenerCasoLimiteHandler : IRequestHandler<ObtenerCasoLimite, Result<CasoLimiteDetalleDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly IRankingRepository _rankings;
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly IDirectorioDeEvaluadores _directorio;
    private readonly ResolutorDeDecisor _decisores;
    private readonly ResolutorDeConflictosDelDecisor _conflictos;

    public ObtenerCasoLimiteHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        IRankingRepository rankings,
        IEvaluacionRepository evaluaciones,
        IDirectorioDeEvaluadores directorio,
        ResolutorDeDecisor decisores,
        ResolutorDeConflictosDelDecisor conflictos)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _rankings = rankings;
        _evaluaciones = evaluaciones;
        _directorio = directorio;
        _decisores = decisores;
        _conflictos = conflictos;
    }

    public async Task<Result<CasoLimiteDetalleDto>> Handle(ObtenerCasoLimite q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var cicloId = cicloDePostulacion.Valor.CicloId;
        var ranking = await _rankings.ObtenerDelCiclo(cicloId, ct);
        if (ranking is null)
            return RankingErrors.NoEncontrado;

        var casoId = new CasoLimiteId(q.CasoLimiteId);
        var caso = ranking.CasosLimite.SingleOrDefault(c => c.Id == casoId);
        if (caso is null)
            return RankingErrors.CasoLimiteNoEncontrado;

        var decisor = await _decisores.Desde(new ProgramaId(q.ProgramaId), ct);
        if (decisor.EsFallo)
            return decisor.Error;

        var involucradas = PosicionesDe(ranking, caso.PostulacionesInvolucradas);
        var candidatas = CandidatasQueCaben(ranking, caso);
        var postulantes = involucradas.Select(p => p.PostulanteId)
            .Concat(candidatas.Select(p => p.PostulanteId))
            .Distinct()
            .ToList();

        // El conflicto se verifica antes de exponer evaluaciones, puntajes o montos.
        var conflictos = await _conflictos.Obtener(decisor.Valor, cicloId, postulantes, ct);
        if (conflictos.EsFallo)
            return conflictos.Error;
        if (postulantes.Any(conflictos.Valor.TieneConflictoCon))
            return Error.AccesoDenegado;

        var ids = involucradas.Concat(candidatas).Select(p => p.PostulacionId).Distinct().ToList();
        var evaluaciones = ids.Count == 0
            ? Array.Empty<Evaluacion>()
            : (await _evaluaciones.ObtenerDeLasPostulaciones(ids, ct)).ToArray();
        var enviadas = evaluaciones.Where(e => e.Estado == EstadoEvaluacion.Enviada).ToList();
        var nombres = await NombresDeEvaluadores(enviadas, ct);
        var presupuestoRestante = caso.PresupuestoRestante ?? Dinero.Cero;

        return new CasoLimiteDetalleDto(
            q.ProgramaId,
            cicloId.Valor,
            caso.Id.Valor,
            caso.Tipo.ToString(),
            caso.CuposEnDisputa,
            caso.PresupuestoRestante?.Valor,
            caso.Resuelto,
            caso.BloqueaEmision,
            involucradas.Select(p => ADto(p, enviadas, nombres, presupuestoRestante)).ToList(),
            candidatas.Select(p => ADto(p, enviadas, nombres, presupuestoRestante)).ToList(),
            caso.Resolucion is { } resolucion ? ResolucionDeCasoLimiteDto.Desde(resolucion) : null);
    }

    private static IReadOnlyList<PosicionEnRanking> PosicionesDe(
        Ranking ranking, IReadOnlyList<PostulacionId> ids) =>
        ranking.Posiciones
            .Where(p => ids.Contains(p.PostulacionId))
            .OrderBy(p => p.Posicion)
            .ToList();

    /// <summary>
    /// FA-1: postulaciones posteriores en la lista de espera (ajenas al caso) cuyo monto cabe en el presupuesto
    /// restante. En un empate no aplica.
    /// </summary>
    private static IReadOnlyList<PosicionEnRanking> CandidatasQueCaben(Ranking ranking, CasoLimite caso)
    {
        if (caso.Tipo != TipoDeCasoLimite.PresupuestoInsuficiente)
            return Array.Empty<PosicionEnRanking>();

        var presupuestoRestante = caso.PresupuestoRestante ?? Dinero.Cero;
        return ranking.Posiciones
            .Where(p => p.Ubicacion == UbicacionRespectoDelCorte.ListaDeEspera
                        && !caso.PostulacionesInvolucradas.Contains(p.PostulacionId)
                        && p.MontoEstimado.CabeEn(presupuestoRestante))
            .OrderBy(p => p.Posicion)
            .ToList();
    }

    private static PostulacionDelCasoLimiteDto ADto(
        PosicionEnRanking posicion,
        IReadOnlyList<Evaluacion> enviadas,
        IReadOnlyDictionary<UsuarioId, string> nombres,
        Dinero presupuestoRestante) => new(
        posicion.PostulacionId.Valor,
        posicion.PostulanteId.Valor,
        posicion.NombreDelPostulante,
        posicion.PuntajeConsolidado.Valor,
        posicion.MontoEstimado.Valor,
        enviadas
            .Where(e => e.PostulacionId == posicion.PostulacionId && e.Puntaje is not null)
            .OrderBy(e => e.EvaluadorId.Valor)
            .Select(e => new EvaluacionDelCasoLimiteDto(
                e.Id.Valor,
                e.EvaluadorId.Valor,
                nombres.GetValueOrDefault(e.EvaluadorId, string.Empty),
                e.Puntaje!.Valor,
                e.Notas.Select(n => new NotaDelCasoLimiteDto(
                    n.CriterioId.Valor, n.Puntuacion, n.Comentario?.Texto)).ToList()))
            .ToList(),
        posicion.MontoEstimado.CabeEn(presupuestoRestante));

    private async Task<IReadOnlyDictionary<UsuarioId, string>> NombresDeEvaluadores(
        IReadOnlyCollection<Evaluacion> evaluaciones, CancellationToken ct)
    {
        var nombres = new Dictionary<UsuarioId, string>();
        foreach (var evaluadorId in evaluaciones.Select(e => e.EvaluadorId).Distinct())
        {
            var miembro = await _directorio.Obtener(evaluadorId, ct);
            nombres[evaluadorId] = miembro?.Nombre ?? string.Empty;
        }

        return nombres;
    }
}
