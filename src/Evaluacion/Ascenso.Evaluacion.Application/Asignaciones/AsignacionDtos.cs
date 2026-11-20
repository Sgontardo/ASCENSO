namespace Ascenso.Evaluacion.Application.Asignaciones;

/// <summary>Resultado de la asignación: la fecha límite de revisión del ciclo y las evaluaciones creadas.</summary>
public sealed record AsignacionRealizadaDto(
    DateTimeOffset FechaLimiteDeRevision,
    IReadOnlyList<EvaluacionAsignadaDto> Evaluaciones);

public sealed record EvaluacionAsignadaDto(Guid EvaluacionId, Guid PostulacionId, Guid EvaluadorId);

/// <summary>Bandeja de asignación del ciclo (HU-16 pasos 1 a 3, FA-3).</summary>
public sealed record BandejaDeAsignacionDto(
    Guid CicloId,
    string EstadoRubrica,
    bool EsPrimeraAsignacion,
    DateTimeOffset? FechaLimiteDeRevision,
    bool RevisionCerrada,
    IReadOnlyList<PostulacionEnBandejaDto> Postulaciones);

/// <summary>Una postulación En evaluación con sus evaluaciones frente a su mínimo (RD-07, RD-54).</summary>
public sealed record PostulacionEnBandejaDto(
    Guid PostulacionId,
    Guid PostulanteId,
    string NombreDelPostulante,
    DateTimeOffset RecibidaEn,
    int Validas,
    int Anuladas,
    int Minimo,
    bool TieneExcepcion,
    bool RequiereReasignacion);

/// <summary>Miembros que pueden evaluar la postulación (HU-16 paso 5); con un mensaje si no hay ninguno (FA-4).</summary>
public sealed record EvaluadoresDisponiblesDto(
    Guid PostulacionId,
    IReadOnlyList<EvaluadorDisponibleDto> Evaluadores,
    string? Mensaje)
{
    /// <summary>HU-16 FA-4.</summary>
    public const string MensajeSinDisponibles =
        "No hay evaluadores disponibles: incorpore un miembro al comité o autorice la excepción de evaluador único.";
}

public sealed record EvaluadorDisponibleDto(Guid UsuarioId, string Nombre, string Tipo);
