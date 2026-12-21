using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Comites.AgregarMiembros;

/// <summary>El Coordinador agrega uno o varios miembros al comité del programa (HU-14 pasos 3 a 5).</summary>
[RequierePermiso(PermisosDeEvaluacion.ConformarComite)]
public sealed record AgregarMiembrosAlComite(Guid ProgramaId, IReadOnlyList<Guid> UsuarioIds)
    : IRequest<Result<RespuestaDelComite>>, IComando, IRequiereProgramaACargo;

public sealed class AgregarMiembrosAlComiteValidator : AbstractValidator<AgregarMiembrosAlComite>
{
    public AgregarMiembrosAlComiteValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.UsuarioIds).NotEmpty().WithMessage("Debe seleccionar al menos un miembro.");
        RuleForEach(c => c.UsuarioIds).NotEmpty().WithMessage("Hay un miembro sin identificador.");
    }
}

public sealed class AgregarMiembrosAlComiteHandler
    : IRequestHandler<AgregarMiembrosAlComite, Result<RespuestaDelComite>>
{
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IDirectorioDeEvaluadores _directorio;
    private readonly IReloj _reloj;

    public AgregarMiembrosAlComiteHandler(
        IComiteEvaluadorRepository comites, IDirectorioDeEvaluadores directorio, IReloj reloj)
    {
        _comites = comites;
        _directorio = directorio;
        _reloj = reloj;
    }

    public async Task<Result<RespuestaDelComite>> Handle(AgregarMiembrosAlComite c, CancellationToken ct)
    {
        // FA-2: se vuelve a validar en el servidor que cada persona tenga el rol; si una no lo tiene, no se agrega a nadie.
        var candidatos = new List<MiembroCandidato>();
        foreach (var usuarioId in c.UsuarioIds.Distinct())
        {
            var candidato = await _directorio.Obtener(new UsuarioId(usuarioId), ct);
            if (candidato is null)
                return ComiteErrors.UsuarioSinRolDeEvaluador;
            candidatos.Add(candidato);
        }

        var programaId = new ProgramaId(c.ProgramaId);
        var comite = await _comites.ObtenerDelPrograma(programaId, ct);
        if (comite is null)
        {
            comite = ComiteEvaluador.Conformar(programaId);
            _comites.Agregar(comite);
        }

        var ahora = _reloj.Ahora;
        foreach (var candidato in candidatos)
        {
            var resultado = comite.AgregarMiembro(candidato, ahora);
            if (resultado.EsFallo)
                return resultado.Error;
        }

        return RespuestaDelComite.Desde(comite);
    }
}
