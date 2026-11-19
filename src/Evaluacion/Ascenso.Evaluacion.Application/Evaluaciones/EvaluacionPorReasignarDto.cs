namespace Ascenso.Evaluacion.Application.Evaluaciones;

/// <summary>Evaluación anulada que aparece en la bandeja "Requiere reasignación" del Coordinador.</summary>
public sealed record EvaluacionPorReasignarDto(
    Guid EvaluacionId,
    Guid PostulacionId,
    Guid EvaluadorId,
    string Motivo,
    DateTimeOffset AnuladaEn);
