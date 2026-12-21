using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Comites.DesactivarMiembro;

/// <summary>
/// El Coordinador desactiva a un miembro del comité (HU-14 FA-3). Sus evaluaciones pendientes se anulan
/// después, al procesarse <see cref="MiembroDesactivadoDelComite"/> (RD-39).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.ConformarComite)]
public sealed record DesactivarMiembroDelComite(Guid ProgramaId, Guid UsuarioId)
    : IRequest<Result<RespuestaDelComite>>, IComando, IRequiereProgramaACargo;

public sealed class DesactivarMiembroDelComiteValidator : AbstractValidator<DesactivarMiembroDelComite>
{
    public DesactivarMiembroDelComiteValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.UsuarioId).NotEmpty().WithMessage("Debe indicar el miembro a desactivar.");
    }
}

public sealed class DesactivarMiembroDelComiteHandler
    : IRequestHandler<DesactivarMiembroDelComite, Result<RespuestaDelComite>>
{
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IReloj _reloj;

    public DesactivarMiembroDelComiteHandler(IComiteEvaluadorRepository comites, IReloj reloj)
    {
        _comites = comites;
        _reloj = reloj;
    }

    public async Task<Result<RespuestaDelComite>> Handle(DesactivarMiembroDelComite c, CancellationToken ct)
    {
        var comite = await _comites.ObtenerDelPrograma(new ProgramaId(c.ProgramaId), ct);
        if (comite is null)
            return ComiteErrors.ComiteNoEncontrado;

        var resultado = comite.DesactivarMiembro(new UsuarioId(c.UsuarioId), _reloj.Ahora);
        if (resultado.EsFallo)
            return resultado.Error;

        return RespuestaDelComite.Desde(comite);
    }
}
