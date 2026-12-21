using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.CasosLimite;

/// <summary>Postulación seleccionada con la justificación de la decisión final (HU-23 FA-3).</summary>
public sealed record SeleccionDelCasoLimiteSolicitada(Guid PostulacionId, string? Justificacion);

/// <summary>
/// Resuelve un caso límite del ranking Preliminar (HU-23 CA-23.1 a CA-23.6, FA-1 a FA-5, RD-96 a RD-101).
/// Devuelve el ranking actualizado con el caso resuelto y las posiciones reubicadas.
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.ResolverCasosLimite, PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record ResolverCasoLimite(
    Guid ProgramaId,
    Guid CicloId,
    Guid CasoLimiteId,
    IReadOnlyList<SeleccionDelCasoLimiteSolicitada> Seleccionadas,
    IReadOnlyList<Guid> OrdenListaDeEspera,
    string? JustificacionGeneral)
    : IRequest<Result<RankingDto>>, IComando;

/// <summary>
/// Validación de forma: ids no vacíos y largos máximos. El texto vacío de una justificación se delega al dominio
/// para devolver el mensaje exacto de FA-3 («Es obligatorio justificar la decisión final»).
/// </summary>
public sealed class ResolverCasoLimiteValidator : AbstractValidator<ResolverCasoLimite>
{
    public ResolverCasoLimiteValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.CasoLimiteId).NotEmpty().WithMessage("Debe indicar el caso límite.");
        RuleFor(c => c.Seleccionadas).NotNull().WithMessage("Debe indicar las postulaciones seleccionadas.");
        RuleForEach(c => c.Seleccionadas).ChildRules(seleccion =>
        {
            seleccion.RuleFor(s => s.PostulacionId).NotEmpty().WithMessage("Debe indicar la postulación.");
            seleccion.RuleFor(s => s.Justificacion).MaximumLength(1000)
                .WithMessage("La justificación no puede superar 1000 caracteres.");
        });
        RuleFor(c => c.OrdenListaDeEspera).NotNull().WithMessage("Debe indicar el orden de la lista de espera.");
        RuleForEach(c => c.OrdenListaDeEspera).NotEmpty().WithMessage("El orden de la lista de espera no admite ids vacíos.");
        RuleFor(c => c.JustificacionGeneral).MaximumLength(1000)
            .WithMessage("La justificación general no puede superar 1000 caracteres.");
    }
}

/// <summary>
/// Flujo RD-101: ciclo del programa (404), decisor autorizado (403), lectura del ranking y consulta de conflictos
/// fuera del bloqueo, validación de selecciones y, al final, ciclo con <c>FOR UPDATE</c>, resolución del agregado y
/// <see cref="RankingDto"/> actualizado.
/// </summary>
public sealed class ResolverCasoLimiteHandler : IRequestHandler<ResolverCasoLimite, Result<RankingDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IRankingRepository _rankings;
    private readonly ResolutorDeDecisor _decisores;
    private readonly ResolutorDeConflictosDelDecisor _conflictos;
    private readonly IReloj _reloj;

    public ResolverCasoLimiteHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICicloDeEvaluacionRepository ciclos,
        IRankingRepository rankings,
        ResolutorDeDecisor decisores,
        ResolutorDeConflictosDelDecisor conflictos,
        IReloj reloj)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _ciclos = ciclos;
        _rankings = rankings;
        _decisores = decisores;
        _conflictos = conflictos;
        _reloj = reloj;
    }

    public async Task<Result<RankingDto>> Handle(ResolverCasoLimite c, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(c.CicloId, c.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var decisor = await _decisores.Desde(new ProgramaId(c.ProgramaId), ct); // RD-99
        if (decisor.EsFallo)
            return decisor.Error;

        var cicloId = cicloDePostulacion.Valor.CicloId;
        var casoId = new CasoLimiteId(c.CasoLimiteId);

        // Lectura sin bloqueo para conocer los involucrados antes de consultar los conflictos (RD-101).
        var rankingLeido = await _rankings.ObtenerDelCiclo(cicloId, ct);
        if (rankingLeido is null)
            return RankingErrors.NoEncontrado;

        var caso = rankingLeido.CasosLimite.SingleOrDefault(x => x.Id == casoId);
        if (caso is null)
            return RankingErrors.CasoLimiteNoEncontrado;

        var involucradas = rankingLeido.Posiciones
            .Where(p => caso.PostulacionesInvolucradas.Contains(p.PostulacionId))
            .Select(p => p.PostulanteId)
            .ToList();

        // RD-100: el conflicto se verifica también sobre las posteriores que el decisor selecciona.
        var idsDeLaSolicitud = c.Seleccionadas
            .Select(s => new PostulacionId(s.PostulacionId))
            .ToHashSet();
        var postulantesSeleccionados = rankingLeido.Posiciones
            .Where(p => idsDeLaSolicitud.Contains(p.PostulacionId))
            .Select(p => p.PostulanteId)
            .ToList();
        var postulantesAValidar = involucradas.Concat(postulantesSeleccionados).Distinct().ToList();

        // Consulta externa (Área 7 para el Coordinador) fuera de cualquier bloqueo (RD-101, RD-100).
        var conflictos = await _conflictos.Obtener(decisor.Valor, cicloId, postulantesAValidar, ct);
        if (conflictos.EsFallo)
            return conflictos.Error;
        if (postulantesAValidar.Any(conflictos.Valor.TieneConflictoCon))
            return Error.AccesoDenegado;

        var seleccionadas = new List<SeleccionJustificada>();
        foreach (var seleccion in c.Seleccionadas)
        {
            var creada = SeleccionJustificada.Crear(new PostulacionId(seleccion.PostulacionId), seleccion.Justificacion);
            if (creada.EsFallo)
                return creada.Error; // FA-3 con el mensaje exacto
            seleccionadas.Add(creada.Valor);
        }

        var orden = c.OrdenListaDeEspera.Select(id => new PostulacionId(id)).ToList();

        // Serializa con consolidaciones, emisiones y otras resoluciones (RD-101).
        await _ciclos.ObtenerParaModificar(cicloId, ct);

        var ranking = await _rankings.ObtenerDelCiclo(cicloId, ct);
        if (ranking is null)
            return RankingErrors.NoEncontrado;

        var casoActual = ranking.CasosLimite.SingleOrDefault(x => x.Id == casoId);
        if (casoActual is null)
            return RankingErrors.CasoLimiteNoEncontrado;

        if (decisor.Valor.Rol == RolDecisor.JefaturaDelComite)
        {
            // Los conflictos del ciclo son locales: se recalculan tras el bloqueo por si cambió la composición.
            var actuales = ranking.Posiciones
                .Where(p => casoActual.PostulacionesInvolucradas.Contains(p.PostulacionId))
                .Select(p => p.PostulanteId)
                .Concat(ranking.Posiciones
                    .Where(p => idsDeLaSolicitud.Contains(p.PostulacionId))
                    .Select(p => p.PostulanteId))
                .Distinct()
                .ToList();
            var recalculados = await _conflictos.Obtener(decisor.Valor, cicloId, actuales, ct);
            if (recalculados.EsFallo)
                return recalculados.Error;
            if (actuales.Any(recalculados.Valor.TieneConflictoCon))
                return Error.AccesoDenegado;
            conflictos = recalculados;
        }

        var resultado = ranking.ResolverCasoLimite(
            casoActual.Id, seleccionadas, orden, c.JustificacionGeneral, decisor.Valor, conflictos.Valor, _reloj.Ahora);
        if (resultado.EsFallo)
            return resultado.Error;

        return RankingDto.Desde(ranking);
    }
}
