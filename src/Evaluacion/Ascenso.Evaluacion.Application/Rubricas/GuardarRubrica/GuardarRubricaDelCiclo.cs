using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rubricas.GuardarRubrica;

/// <summary>Un criterio tal como llega en la solicitud: el dominio valida su contenido.</summary>
public sealed record CriterioSolicitado(string? Nombre, string? Descripcion, decimal Peso, decimal Minimo, decimal Maximo);

/// <summary>
/// El Coordinador guarda la rúbrica del ciclo: la deja Vigente o la modifica antes de la primera asignación
/// (HU-15 pasos 5 a 7, FA-1 a FA-4).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.ConfigurarRubrica)]
public sealed record GuardarRubricaDelCiclo(
    Guid ProgramaId,
    Guid CicloId,
    IReadOnlyList<CriterioSolicitado>? Criterios,
    decimal? UmbralDeDiscrepancia,
    decimal? PuntajeMinimoDeAprobacion)
    : IRequest<Result<RubricaDto>>, IComando, IRequiereProgramaACargo;

/// <summary>Solo la forma de la solicitud (400); las reglas del negocio las valida el agregado (422).</summary>
public sealed class GuardarRubricaDelCicloValidator : AbstractValidator<GuardarRubricaDelCiclo>
{
    public const int LargoMaximoDelNombre = 100;
    public const int LargoMaximoDeLaDescripcion = 1000;

    public GuardarRubricaDelCicloValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.Criterios).NotNull().WithMessage("Debe enviar la lista de criterios.");
        RuleFor(c => c.UmbralDeDiscrepancia).NotNull().WithMessage("Debe indicar el umbral de discrepancia.");
        RuleForEach(c => c.Criterios).ChildRules(criterio =>
        {
            criterio.RuleFor(c => c.Nombre).MaximumLength(LargoMaximoDelNombre)
                .WithMessage($"El nombre del criterio admite hasta {LargoMaximoDelNombre} caracteres.");
            criterio.RuleFor(c => c.Descripcion).MaximumLength(LargoMaximoDeLaDescripcion)
                .WithMessage($"La descripción del criterio admite hasta {LargoMaximoDeLaDescripcion} caracteres.");
        });
    }
}

public sealed class GuardarRubricaDelCicloHandler : IRequestHandler<GuardarRubricaDelCiclo, Result<RubricaDto>>
{
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ICatalogoDeCiclos _catalogo;
    private readonly ILecturaDeRubricas _lectura;
    private readonly IReloj _reloj;

    public GuardarRubricaDelCicloHandler(
        ICicloDeEvaluacionRepository ciclos, ICatalogoDeCiclos catalogo, ILecturaDeRubricas lectura, IReloj reloj)
    {
        _ciclos = ciclos;
        _catalogo = catalogo;
        _lectura = lectura;
        _reloj = reloj;
    }

    public async Task<Result<RubricaDto>> Handle(GuardarRubricaDelCiclo c, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogo.ObtenerDelPrograma(c.CicloId, c.ProgramaId, ct);
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;
        var postulacion = cicloDePostulacion.Valor;

        var ciclo = await _ciclos.Obtener(postulacion.CicloId, ct);
        var esNuevo = ciclo is null;
        ciclo ??= CicloDeEvaluacion.Abrir(postulacion.CicloId, postulacion.ProgramaId, postulacion.Apertura);

        var resultado = ciclo.GuardarRubrica(ADefinicion(c), _reloj.Ahora);
        if (resultado.EsFallo)
            return resultado.Error;

        if (esNuevo)
            _ciclos.Agregar(ciclo);

        var hayAnterior = await _lectura.HayRubricaAnterior(postulacion.ProgramaId, postulacion.Apertura, ct);
        return RubricaDto.Desde(ciclo, hayAnterior);
    }

    private static DefinicionDeRubrica ADefinicion(GuardarRubricaDelCiclo c) => new(
        (c.Criterios ?? Array.Empty<CriterioSolicitado>())
            .Select(k => new DefinicionDeCriterio(k.Nombre, k.Descripcion, k.Peso, k.Minimo, k.Maximo))
            .ToList(),
        c.UmbralDeDiscrepancia ?? 0m,
        c.PuntajeMinimoDeAprobacion);
}
