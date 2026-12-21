using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Comites.Consultas;

// ── Obtener el comité del programa (HU-14 paso 2) ────────────────────────────────────────────────

[RequierePermiso(PermisosDeEvaluacion.ConformarComite)]
public sealed record ObtenerComiteDelPrograma(Guid ProgramaId)
    : IRequest<Result<ComiteDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerComiteDelProgramaHandler : IRequestHandler<ObtenerComiteDelPrograma, Result<ComiteDto>>
{
    private readonly ILecturaDelComite _lectura;

    public ObtenerComiteDelProgramaHandler(ILecturaDelComite lectura) => _lectura = lectura;

    public async Task<Result<ComiteDto>> Handle(ObtenerComiteDelPrograma q, CancellationToken ct) =>
        await _lectura.ObtenerComite(new ProgramaId(q.ProgramaId), ct) ?? ComiteDto.Vacio(q.ProgramaId);
}

// ── Buscar candidatos para agregar al comité (HU-14 paso 3, FA-2) ──────────────────────────────────

public sealed record CandidatoDto(Guid UsuarioId, string Nombre, string Tipo);

public sealed record CandidatosAlComiteDto(IReadOnlyList<CandidatoDto> Candidatos, string? Mensaje);

[RequierePermiso(PermisosDeEvaluacion.ConformarComite)]
public sealed record BuscarCandidatosAlComite(Guid ProgramaId, string Texto)
    : IRequest<Result<CandidatosAlComiteDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class BuscarCandidatosAlComiteValidator : AbstractValidator<BuscarCandidatosAlComite>
{
    public BuscarCandidatosAlComiteValidator()
    {
        RuleFor(q => q.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(q => q.Texto).NotNull().MaximumLength(100).WithMessage("El texto de búsqueda es demasiado largo.");
    }
}

public sealed class BuscarCandidatosAlComiteHandler
    : IRequestHandler<BuscarCandidatosAlComite, Result<CandidatosAlComiteDto>>
{
    /// <summary>Mensaje de HU-14 FA-2: quien no tiene el rol no aparece y debe darse de alta primero.</summary>
    public const string MensajeSinResultados =
        "No se encontraron personas con el rol de Miembro del comité evaluador. " +
        "Si la persona no aparece, debe darse de alta primero en la administración de usuarios (Área 7).";

    private readonly IDirectorioDeEvaluadores _directorio;

    public BuscarCandidatosAlComiteHandler(IDirectorioDeEvaluadores directorio) => _directorio = directorio;

    public async Task<Result<CandidatosAlComiteDto>> Handle(BuscarCandidatosAlComite q, CancellationToken ct)
    {
        var encontrados = await _directorio.Buscar(q.Texto.Trim(), ct);
        var candidatos = encontrados
            .Select(c => new CandidatoDto(c.UsuarioId.Valor, c.Nombre, c.Tipo.ToString()))
            .OrderBy(c => c.Nombre)
            .ToList();

        return new CandidatosAlComiteDto(candidatos, candidatos.Count == 0 ? MensajeSinResultados : null);
    }
}
