using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Asignaciones.Consultas;

// ── Bandeja de asignación del ciclo (HU-16 pasos 1 a 3, FA-3) ──────────────────────────────────

/// <summary>
/// Postulaciones En evaluación del ciclo con sus evaluaciones válidas y Anuladas frente a su mínimo, y el estado
/// de la rúbrica y del periodo de revisión. Las que "Requieren reasignación" van primero (RD-54).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.AsignarEvaluadores)]
public sealed record ObtenerBandejaDeAsignacion(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<BandejaDeAsignacionDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerBandejaDeAsignacionValidator : AbstractValidator<ObtenerBandejaDeAsignacion>
{
    public ObtenerBandejaDeAsignacionValidator()
    {
        RuleFor(q => q.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(q => q.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
    }
}

public sealed class ObtenerBandejaDeAsignacionHandler
    : IRequestHandler<ObtenerBandejaDeAsignacion, Result<BandejaDeAsignacionDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly ILecturaDeAsignaciones _lectura;

    public ObtenerBandejaDeAsignacionHandler(
        ICatalogoDeCiclos catalogoDeCiclos, ICatalogoDePostulaciones postulaciones, ILecturaDeAsignaciones lectura)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _postulaciones = postulaciones;
        _lectura = lectura;
    }

    public async Task<Result<BandejaDeAsignacionDto>> Handle(ObtenerBandejaDeAsignacion q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;
        var cicloId = cicloDePostulacion.Valor.CicloId;

        // Sin ciclo de evaluación, la rúbrica nunca se guardó: Borrador y periodo sin iniciar.
        var ciclo = await _lectura.ObtenerCiclo(cicloId, ct) ?? new CicloEnAsignacion(
            nameof(EstadoRubrica.Borrador), nameof(EstadoPeriodo.NoIniciado), null, new HashSet<PostulacionId>());
        var conteos = await _lectura.ContarPorPostulacion(cicloId, ct);
        var postulaciones = await _postulaciones.ObtenerEnEvaluacion(cicloId, ct);

        var enBandeja = postulaciones
            .Where(p => p.CicloId == cicloId)
            .Select(p => EnBandeja(p, conteos.GetValueOrDefault(p.PostulacionId), ciclo.ConExcepcion))
            .OrderByDescending(p => p.RequiereReasignacion)
            .ThenBy(p => p.RecibidaEn)
            .ToList();

        return new BandejaDeAsignacionDto(
            cicloId.Valor,
            ciclo.EstadoRubrica,
            ciclo.EstadoPeriodo == nameof(EstadoPeriodo.NoIniciado),
            ciclo.FechaLimiteDeRevision,
            ciclo.EstadoPeriodo == nameof(EstadoPeriodo.Cerrado),
            enBandeja);
    }

    private static PostulacionEnBandejaDto EnBandeja(
        PostulacionEnEvaluacion postulacion, ConteoDeEvaluaciones? conteo, IReadOnlySet<PostulacionId> conExcepcion)
    {
        var tieneExcepcion = conExcepcion.Contains(postulacion.PostulacionId);
        var situacion = new SituacionDeLaPostulacion(
            conteo?.Validas ?? 0,
            conteo?.Anuladas ?? 0,
            tieneExcepcion ? CicloDeEvaluacion.MinimoConExcepcion : CicloDeEvaluacion.MinimoDeEvaluaciones);

        return new PostulacionEnBandejaDto(
            postulacion.PostulacionId.Valor, postulacion.PostulanteId.Valor, postulacion.NombreDelPostulante,
            postulacion.RecibidaEn, situacion.Validas, situacion.Anuladas, situacion.Minimo, tieneExcepcion,
            situacion.RequiereReasignacion);
    }
}

// ── Evaluadores disponibles para una postulación (HU-16 paso 5, FA-4) ──────────────────────────

/// <summary>
/// Miembros activos del comité sin conflicto con el postulante en el ciclo y sin evaluación previa de la
/// postulación. Usa el mismo <see cref="ServicioDeAsignacion"/> que el comando, para que lo ofrecido y lo
/// aceptado coincidan (CA-16.4, RD-50 a RD-52).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.AsignarEvaluadores)]
public sealed record ObtenerEvaluadoresDisponibles(Guid ProgramaId, Guid CicloId, Guid PostulacionId)
    : IRequest<Result<EvaluadoresDisponiblesDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerEvaluadoresDisponiblesValidator : AbstractValidator<ObtenerEvaluadoresDisponibles>
{
    public ObtenerEvaluadoresDisponiblesValidator()
    {
        RuleFor(q => q.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(q => q.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(q => q.PostulacionId).NotEmpty().WithMessage("Debe indicar la postulación.");
    }
}

public sealed class ObtenerEvaluadoresDisponiblesHandler
    : IRequestHandler<ObtenerEvaluadoresDisponibles, Result<EvaluadoresDisponiblesDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly ServicioDeAsignacion _servicio;

    public ObtenerEvaluadoresDisponiblesHandler(
        ICatalogoDeCiclos catalogoDeCiclos, ICatalogoDePostulaciones postulaciones, IComiteEvaluadorRepository comites,
        IEvaluacionRepository evaluaciones, ServicioDeAsignacion servicio)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _postulaciones = postulaciones;
        _comites = comites;
        _evaluaciones = evaluaciones;
        _servicio = servicio;
    }

    public async Task<Result<EvaluadoresDisponiblesDto>> Handle(ObtenerEvaluadoresDisponibles q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;
        var (cicloId, programaId, _, _) = cicloDePostulacion.Valor;

        var postulacionId = new PostulacionId(q.PostulacionId);
        var postulacion = (await _postulaciones.ObtenerEnEvaluacion(cicloId, ct))
            .FirstOrDefault(p => p.PostulacionId == postulacionId && p.CicloId == cicloId);
        if (postulacion is null)
            return AsignacionErrors.PostulacionNoEnEvaluacion(postulacionId); // RD-48

        var comite = await _comites.ObtenerDelPrograma(programaId, ct) ?? ComiteEvaluador.Conformar(programaId);
        var evaluaciones = await _evaluaciones.ObtenerDeLasPostulaciones(new[] { postulacionId }, ct);
        var conflictos = await _evaluaciones.MiembrosConConflictoCon(postulacion.PostulanteId, cicloId, ct);

        var disponibles = _servicio.EvaluadoresDisponibles(comite, evaluaciones, conflictos)
            .OrderBy(m => m.Nombre)
            .Select(m => new EvaluadorDisponibleDto(m.UsuarioId.Valor, m.Nombre, m.Tipo.ToString()))
            .ToList();

        return new EvaluadoresDisponiblesDto(
            postulacionId.Valor, disponibles,
            disponibles.Count == 0 ? EvaluadoresDisponiblesDto.MensajeSinDisponibles : null);
    }
}
