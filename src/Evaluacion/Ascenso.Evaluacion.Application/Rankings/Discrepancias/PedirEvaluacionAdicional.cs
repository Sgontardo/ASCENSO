using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Discrepancias;

/// <summary>
/// El Coordinador pide una evaluación adicional a un miembro activo sin conflicto ni evaluación previa de la
/// postulación, con una fecha límite propia futura (HU-22 pasos 2 y 3, RD-91, RD-93).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EmitirRanking)]
public sealed record PedirEvaluacionAdicional(
    Guid ProgramaId,
    Guid CicloId,
    Guid PostulacionId,
    Guid EvaluadorId,
    DateTimeOffset FechaLimite)
    : IRequest<Result<EvaluacionAdicionalSolicitadaDto>>, IComando, IRequiereProgramaACargo;

public sealed class PedirEvaluacionAdicionalValidator : AbstractValidator<PedirEvaluacionAdicional>
{
    public PedirEvaluacionAdicionalValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.PostulacionId).NotEmpty().WithMessage("Debe indicar la postulación.");
        RuleFor(c => c.EvaluadorId).NotEmpty().WithMessage("Debe indicar el evaluador adicional.");
        RuleFor(c => c.FechaLimite)
            .Must(fechaLimite => fechaLimite != default)
            .WithMessage("Debe indicar la fecha límite de la evaluación adicional.");
    }
}

public sealed class PedirEvaluacionAdicionalHandler
    : IRequestHandler<PedirEvaluacionAdicional, Result<EvaluacionAdicionalSolicitadaDto>>
{
    private readonly ContextoDeResolucion _contexto;
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly ServicioDeAsignacion _servicioDeAsignacion;
    private readonly IReloj _reloj;

    public PedirEvaluacionAdicionalHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICatalogoDePostulaciones postulaciones,
        IConflictosDelCoordinador conflictos,
        ICicloDeEvaluacionRepository ciclos,
        IRankingRepository rankings,
        IComiteEvaluadorRepository comites,
        IEvaluacionRepository evaluaciones,
        ServicioDeAsignacion servicioDeAsignacion,
        IUsuarioActual usuario,
        IReloj reloj)
    {
        _contexto = new ContextoDeResolucion(
            catalogoDeCiclos, postulaciones, conflictos, ciclos, rankings, evaluaciones, usuario);
        _comites = comites;
        _evaluaciones = evaluaciones;
        _servicioDeAsignacion = servicioDeAsignacion;
        _reloj = reloj;
    }

    public async Task<Result<EvaluacionAdicionalSolicitadaDto>> Handle(
        PedirEvaluacionAdicional c, CancellationToken ct)
    {
        var cargado = await _contexto.Cargar(c.ProgramaId, c.CicloId, c.PostulacionId, ct);
        if (cargado.EsFallo)
            return cargado.Error;

        var (ciclo, ranking, postulacion, conflictos, evaluaciones) = cargado.Valor;
        var ahora = _reloj.Ahora;

        // RD-93: Preliminar, posición pendiente, sin otra adicional vigente y Coordinador sin conflicto.
        var pendiente = ranking.AsegurarResolucionPendiente(
            postulacion.PostulacionId, evaluaciones, _contexto.Decisor, conflictos, ahora);
        if (pendiente.EsFallo)
            return pendiente.Error;

        var comite = await _comites.ObtenerDelPrograma(ciclo.ProgramaId, ct)
                     ?? ComiteEvaluador.Conformar(ciclo.ProgramaId);
        var conflictosDeEvaluadores = await _evaluaciones.MiembrosConConflictoCon(
            postulacion.PostulanteId, ciclo.Id, ct);

        var creada = _servicioDeAsignacion.AsignarAdicional(
            new SolicitudDeEvaluacionAdicional(
                postulacion.PostulacionId, postulacion.PostulanteId, new UsuarioId(c.EvaluadorId), c.FechaLimite),
            comite, ciclo, evaluaciones, conflictosDeEvaluadores, ahora);
        if (creada.EsFallo)
            return creada.Error;

        var adicional = creada.Valor;
        _evaluaciones.Agregar(adicional);

        return new EvaluacionAdicionalSolicitadaDto(
            adicional.Id.Valor,
            adicional.PostulacionId.Valor,
            adicional.EvaluadorId.Valor,
            adicional.Estado.ToString(),
            adicional.FechaLimiteAdicional!.Valor,
            adicional.AsignadaEn!.Value);
    }
}
