using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Discrepancias;

/// <summary>
/// El Coordinador confirma el consolidado con una justificación no vacía: quita la marca sin cambiar el consolidado
/// ni las evaluaciones (HU-22 FA-1, CA-22.2, CA-22.3, RD-93).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EmitirRanking)]
public sealed record ConfirmarPuntajeEnDiscrepancia(
    Guid ProgramaId,
    Guid CicloId,
    Guid PostulacionId,
    string? Justificacion)
    : IRequest<Result<DiscrepanciaResueltaDto>>, IComando, IRequiereProgramaACargo;

public sealed class ConfirmarPuntajeEnDiscrepanciaValidator : AbstractValidator<ConfirmarPuntajeEnDiscrepancia>
{
    public const int LargoMaximoDeLaJustificacion = 1000;

    public ConfirmarPuntajeEnDiscrepanciaValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.PostulacionId).NotEmpty().WithMessage("Debe indicar la postulación.");
        RuleFor(c => c.Justificacion)
            .NotEmpty().WithMessage("Debe justificar la decisión sobre la discrepancia.")
            .MaximumLength(LargoMaximoDeLaJustificacion)
            .WithMessage($"La justificación admite hasta {LargoMaximoDeLaJustificacion} caracteres.");
    }
}

public sealed class ConfirmarPuntajeEnDiscrepanciaHandler
    : IRequestHandler<ConfirmarPuntajeEnDiscrepancia, Result<DiscrepanciaResueltaDto>>
{
    private readonly ContextoDeResolucion _contexto;
    private readonly IReloj _reloj;

    public ConfirmarPuntajeEnDiscrepanciaHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICatalogoDePostulaciones postulaciones,
        IConflictosDelCoordinador conflictos,
        ICicloDeEvaluacionRepository ciclos,
        IRankingRepository rankings,
        IEvaluacionRepository evaluaciones,
        IUsuarioActual usuario,
        IReloj reloj)
    {
        _contexto = new ContextoDeResolucion(
            catalogoDeCiclos, postulaciones, conflictos, ciclos, rankings, evaluaciones, usuario);
        _reloj = reloj;
    }

    public async Task<Result<DiscrepanciaResueltaDto>> Handle(
        ConfirmarPuntajeEnDiscrepancia c, CancellationToken ct)
    {
        var cargado = await _contexto.Cargar(c.ProgramaId, c.CicloId, c.PostulacionId, ct);
        if (cargado.EsFallo)
            return cargado.Error;

        var (_, ranking, postulacion, conflictos, evaluaciones) = cargado.Valor;
        var ahora = _reloj.Ahora;

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            postulacion.PostulacionId, c.Justificacion, evaluaciones, _contexto.Decisor, conflictos, ahora);
        if (resultado.EsFallo)
            return resultado.Error;

        var posicion = ranking.Posiciones.Single(p => p.PostulacionId == postulacion.PostulacionId);
        return new DiscrepanciaResueltaDto(
            posicion.PostulacionId.Valor,
            posicion.Discrepancia!.FormaDeResolucion!,
            posicion.Discrepancia.Justificacion,
            posicion.PuntajeConsolidado.Valor,
            posicion.Discrepancia.Diferencia,
            ahora);
    }
}
