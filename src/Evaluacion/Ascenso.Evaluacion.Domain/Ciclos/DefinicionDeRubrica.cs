namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>
/// Lo que el Coordinador envía al guardar la rúbrica, todavía <b>sin validar</b> (HU-15 pasos 3 y 4).
/// <see cref="CicloDeEvaluacion.GuardarRubrica"/> la valida y, si es correcta, la convierte en la rúbrica.
/// </summary>
public sealed record DefinicionDeRubrica(
    IReadOnlyList<DefinicionDeCriterio>? Criterios,
    decimal UmbralDeDiscrepancia,
    decimal? PuntajeMinimoDeAprobacion);

/// <summary>Un criterio tal como lo escribe el Coordinador: nombre, descripción, peso y rango.</summary>
public sealed record DefinicionDeCriterio(
    string? Nombre,
    string? Descripcion,
    decimal Peso,
    decimal Minimo,
    decimal Maximo);
