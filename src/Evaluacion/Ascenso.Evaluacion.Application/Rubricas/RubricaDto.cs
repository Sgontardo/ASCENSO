using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Rubricas;

/// <summary>Criterio de la rúbrica tal como lo ve el Coordinador (HU-15 paso 3).</summary>
public sealed record CriterioDto(Guid CriterioId, string Nombre, string Descripcion, decimal Peso, decimal Minimo, decimal Maximo);

/// <summary>
/// Rúbrica de un ciclo. <see cref="HayRubricaAnterior"/> indica si se puede ofrecer copiar la del ciclo anterior
/// (HU-15 paso 2, RD-45).
/// </summary>
public sealed record RubricaDto(
    Guid CicloId,
    Guid ProgramaId,
    string Estado,
    IReadOnlyList<CriterioDto> Criterios,
    decimal? UmbralDeDiscrepancia,
    decimal? PuntajeMinimoDeAprobacion,
    bool HayRubricaAnterior)
{
    /// <summary>Rúbrica de un ciclo que todavía no tiene ciclo de evaluación: Borrador sin criterios.</summary>
    public static RubricaDto Borrador(CicloId cicloId, ProgramaId programaId) => new(
        cicloId.Valor, programaId.Valor, nameof(EstadoRubrica.Borrador),
        Array.Empty<CriterioDto>(), null, null, false);

    public static RubricaDto Desde(CicloDeEvaluacion ciclo, bool hayRubricaAnterior) => new(
        ciclo.Id.Valor,
        ciclo.ProgramaId.Valor,
        ciclo.Rubrica.Estado.ToString(),
        ciclo.Rubrica.Criterios
            .OrderBy(c => c.Orden)
            .Select(c => new CriterioDto(c.Id.Valor, c.Nombre, c.Descripcion, c.Peso.Valor, c.Rango.Minimo, c.Rango.Maximo))
            .ToList(),
        ciclo.Rubrica.Umbral?.Puntos,
        ciclo.Rubrica.PuntajeMinimo?.Valor,
        hayRubricaAnterior);
}

/// <summary>Rúbrica del ciclo anterior que se ofrece como punto de partida; copiarla no cambia nada (RD-45).</summary>
public sealed record RubricaAnteriorDto(
    Guid CicloId,
    string Estado,
    IReadOnlyList<CriterioDto> Criterios,
    decimal UmbralDeDiscrepancia,
    decimal? PuntajeMinimoDeAprobacion);
