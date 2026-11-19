using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Una evaluación quedó Anulada: deja de contar para el mínimo y el consolidado (RD-07)
/// y su postulación aparece en la bandeja "Requiere reasignación" del Coordinador.
/// </summary>
public sealed record EvaluacionAnulada(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    PostulacionId PostulacionId,
    UsuarioId EvaluadorId,
    MotivoDeAnulacion Motivo,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
