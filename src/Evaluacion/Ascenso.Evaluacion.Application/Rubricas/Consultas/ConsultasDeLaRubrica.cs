using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rubricas.Consultas;

// ── Obtener la rúbrica del ciclo (HU-15 pasos 1 y 2) ────────────────────────────────────────────

/// <summary>
/// La rúbrica del ciclo. Si aún no se guardó ninguna, un Borrador vacío, sin escribir nada; en ambos casos
/// indica si se puede ofrecer la rúbrica del ciclo anterior (RD-45).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.ConfigurarRubrica)]
public sealed record ObtenerRubricaDelCiclo(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<RubricaDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerRubricaDelCicloValidator : AbstractValidator<ObtenerRubricaDelCiclo>
{
    public ObtenerRubricaDelCicloValidator()
    {
        RuleFor(q => q.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(q => q.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
    }
}

public sealed class ObtenerRubricaDelCicloHandler : IRequestHandler<ObtenerRubricaDelCiclo, Result<RubricaDto>>
{
    private readonly ICatalogoDeCiclos _catalogo;
    private readonly ILecturaDeRubricas _lectura;

    public ObtenerRubricaDelCicloHandler(ICatalogoDeCiclos catalogo, ILecturaDeRubricas lectura)
    {
        _catalogo = catalogo;
        _lectura = lectura;
    }

    public async Task<Result<RubricaDto>> Handle(ObtenerRubricaDelCiclo q, CancellationToken ct)
    {
        var ciclo = await _catalogo.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct);
        if (ciclo.EsFallo)
            return ciclo.Error;

        var rubrica = await _lectura.ObtenerRubrica(ciclo.Valor.CicloId, ct)
                      ?? RubricaDto.Borrador(ciclo.Valor.CicloId, ciclo.Valor.ProgramaId);
        var hayAnterior = await _lectura.HayRubricaAnterior(ciclo.Valor.ProgramaId, ciclo.Valor.Apertura, ct);

        return rubrica with { HayRubricaAnterior = hayAnterior };
    }
}

// ── Rúbrica del ciclo anterior para copiar (HU-15 paso 2, RD-45) ─────────────────────────────────

/// <summary>
/// La rúbrica Vigente o Congelada del ciclo más reciente del mismo programa, o null. Es solo un punto de partida:
/// no crea ni cambia ninguna rúbrica.
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.ConfigurarRubrica)]
public sealed record ObtenerRubricaDelCicloAnterior(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<RubricaAnteriorDto?>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerRubricaDelCicloAnteriorValidator : AbstractValidator<ObtenerRubricaDelCicloAnterior>
{
    public ObtenerRubricaDelCicloAnteriorValidator()
    {
        RuleFor(q => q.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(q => q.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
    }
}

public sealed class ObtenerRubricaDelCicloAnteriorHandler
    : IRequestHandler<ObtenerRubricaDelCicloAnterior, Result<RubricaAnteriorDto?>>
{
    private readonly ICatalogoDeCiclos _catalogo;
    private readonly ILecturaDeRubricas _lectura;

    public ObtenerRubricaDelCicloAnteriorHandler(ICatalogoDeCiclos catalogo, ILecturaDeRubricas lectura)
    {
        _catalogo = catalogo;
        _lectura = lectura;
    }

    public async Task<Result<RubricaAnteriorDto?>> Handle(ObtenerRubricaDelCicloAnterior q, CancellationToken ct)
    {
        var ciclo = await _catalogo.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct);
        if (ciclo.EsFallo)
            return Result.Fallo<RubricaAnteriorDto?>(ciclo.Error);

        var anterior = await _lectura.ObtenerRubricaAnterior(ciclo.Valor.ProgramaId, ciclo.Valor.Apertura, ct);
        return Result.Exito(anterior);
    }
}
