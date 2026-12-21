using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Comites.DesignarJefatura;

/// <summary>El Coordinador designa la jefatura del comité (HU-14 paso 6, FA-4, CA-14.3).</summary>
[RequierePermiso(PermisosDeEvaluacion.ConformarComite)]
public sealed record DesignarJefaturaDelComite(Guid ProgramaId, Guid UsuarioId)
    : IRequest<Result<RespuestaDelComite>>, IComando, IRequiereProgramaACargo;

public sealed class DesignarJefaturaDelComiteValidator : AbstractValidator<DesignarJefaturaDelComite>
{
    public DesignarJefaturaDelComiteValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.UsuarioId).NotEmpty().WithMessage("Debe indicar el miembro que será la jefatura.");
    }
}

public sealed class DesignarJefaturaDelComiteHandler
    : IRequestHandler<DesignarJefaturaDelComite, Result<RespuestaDelComite>>
{
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IReloj _reloj;

    public DesignarJefaturaDelComiteHandler(IComiteEvaluadorRepository comites, IReloj reloj)
    {
        _comites = comites;
        _reloj = reloj;
    }

    public async Task<Result<RespuestaDelComite>> Handle(DesignarJefaturaDelComite c, CancellationToken ct)
    {
        var comite = await _comites.ObtenerDelPrograma(new ProgramaId(c.ProgramaId), ct);
        if (comite is null)
            return ComiteErrors.ComiteNoEncontrado;

        var resultado = comite.DesignarJefatura(new UsuarioId(c.UsuarioId), _reloj.Ahora);
        if (resultado.EsFallo)
            return resultado.Error;

        return RespuestaDelComite.Desde(comite);
    }
}
