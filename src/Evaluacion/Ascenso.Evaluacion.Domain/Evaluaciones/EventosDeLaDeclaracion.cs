using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// El evaluador declaró que no tiene conflicto de interés con el postulante; desde ahora puede ver el expediente
/// (HU-17 paso 4, CA-17.2). Queda en la bitácora como evidencia de que la regla RN-02 se cumplió.
/// </summary>
public sealed record DeclaracionSinConflictoRegistrada(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    CicloId CicloId,
    PostulacionId PostulacionId,
    UsuarioId EvaluadorId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// El evaluador declaró conflicto de interés con el postulante (HU-17 FA-1). Es de auditoría: lleva la causa y la
/// explicación, que no forman parte de la alerta al Coordinador; esa alerta sale de <see cref="EvaluacionAnulada"/> (RD-61).
/// </summary>
public sealed record ConflictoDeInteresDeclarado(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    CicloId CicloId,
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    UsuarioId EvaluadorId,
    CausaDeConflicto Causa,
    string Explicacion,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
