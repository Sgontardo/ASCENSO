using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>Un criterio tal como queda registrado en la bitácora (RN-03).</summary>
public sealed record CriterioRegistrado(
    CriterioId CriterioId,
    string Nombre,
    string Descripcion,
    decimal Peso,
    decimal Minimo,
    decimal Maximo);

/// <summary>La rúbrica del ciclo pasó de Borrador a Vigente (HU-15 paso 7).</summary>
public sealed record RubricaGuardada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    IReadOnlyList<CriterioRegistrado> Criterios,
    decimal UmbralDeDiscrepancia,
    decimal? PuntajeMinimoDeAprobacion,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Se cambió una rúbrica Vigente antes de la primera asignación (HU-15 FA-3).</summary>
public sealed record RubricaModificada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    IReadOnlyList<CriterioRegistrado> Criterios,
    decimal UmbralDeDiscrepancia,
    decimal? PuntajeMinimoDeAprobacion,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// El Coordinador autorizó que una postulación tenga una sola evaluación válida, con su justificación
/// (HU-16 FA-1, RN-07, RN-03).
/// </summary>
public sealed record ExcepcionDeEvaluadorUnicoAutorizada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    PostulacionId PostulacionId,
    string Justificacion,
    UsuarioId CoordinadorId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>La primera asignación de evaluadores del ciclo congeló la rúbrica (RD-06, HU-15 paso 8).</summary>
public sealed record RubricaCongelada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
