using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Puntuación y comentario de un criterio de la rúbrica (HU-18). Ambos son opcionales para que el borrador guarde lo
/// ingresado sin completar (FA-1); la completitud y el rango los verifica <c>Rubrica.VerificarNotas</c> (RD-64).
/// </summary>
public sealed record NotaDeCriterio(CriterioId CriterioId, decimal? Puntuacion, Comentario? Comentario)
{
    /// <summary>Tiene puntuación y comentario: lo que exige el envío (FA-2).</summary>
    public bool EstaCompleta => Puntuacion is not null && Comentario is not null;
}
