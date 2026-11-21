using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// El evaluador envió su evaluación con el puntaje calculado (HU-18 paso 8, CA-18.1). Es de auditoría y lleva el
/// puntaje, pero **no** las notas ni los comentarios, que quedan solo en la evaluación (RN-08, RD-69).
/// </summary>
public sealed record EvaluacionEnviada(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    CicloId CicloId,
    PostulacionId PostulacionId,
    UsuarioId EvaluadorId,
    decimal Puntaje,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
