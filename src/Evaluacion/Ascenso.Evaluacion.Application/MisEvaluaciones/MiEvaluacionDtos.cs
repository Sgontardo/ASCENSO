using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rubricas;

namespace Ascenso.Evaluacion.Application.MisEvaluaciones;

/// <summary>Estado de la declaración de conflicto, tal como lo ve el evaluador (HU-17).</summary>
public static class EstadoDeLaDeclaracion
{
    public const string Pendiente = "Pendiente";
    public const string SinConflicto = "SinConflicto";
    public const string ConConflicto = "ConConflicto";

    public static string Desde(bool? tieneConflicto) => tieneConflicto switch
    {
        null => Pendiente,
        false => SinConflicto,
        true => ConConflicto
    };
}

/// <summary>
/// Una evaluación en la bandeja del evaluador (HU-17 pasos 1 y 2, RD-60). Antes de declarar solo identifica al
/// postulante por nombre, universidad y carrera; el expediente se pide aparte y solo si <see cref="PuedeVerExpediente"/>.
/// </summary>
public sealed record MiEvaluacionDto(
    Guid EvaluacionId,
    Guid ProgramaId,
    Guid CicloId,
    Guid PostulacionId,
    string NombreDelPostulante,
    string Universidad,
    string Carrera,
    string Estado,
    string Declaracion,
    DateTimeOffset? DeclaradaEn,
    DateTimeOffset? FechaLimiteDeRevision,
    bool RevisionCerrada,
    bool PuedeVerExpediente);

/// <summary>Resultado de una declaración (HU-17 pasos 3 y 4, FA-1).</summary>
public sealed record DeclaracionRegistradaDto(
    Guid EvaluacionId,
    string Estado,
    string Declaracion,
    DateTimeOffset? DeclaradaEn,
    bool PuedeVerExpediente);

public sealed record ExpedienteDto(
    Guid PostulacionId,
    IReadOnlyList<DatoDelExpediente> Datos,
    IReadOnlyList<DocumentoDelExpediente> Documentos);

/// <summary>Lo que el evaluador ve después de declarar sin conflicto: el expediente y la rúbrica (HU-17 paso 5).</summary>
public sealed record ExpedienteParaEvaluarDto(Guid EvaluacionId, ExpedienteDto Expediente, RubricaDto? Rubrica);
