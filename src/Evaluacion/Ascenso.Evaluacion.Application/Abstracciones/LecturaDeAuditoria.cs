namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>Posición del ranking incluida en el acta de auditoría (sin identificación ni datos socioeconómicos).</summary>
public sealed record PosicionDelActa(
    int Posicion,
    Guid PostulacionId,
    decimal PuntajeConsolidado,
    string Ubicacion);

/// <summary>Datos del acta del comité: ranking Emitido del ciclo (Tarea 5.3, §7.2).</summary>
public sealed record ActaDelComite(
    Guid CicloId,
    Guid ProgramaId,
    DateTimeOffset ConsolidadoEn,
    DateTimeOffset? EmitidoEn,
    int CupoDelCiclo,
    decimal PresupuestoDisponible,
    int UltimaPosicionDentro,
    int CupoUsado,
    decimal PresupuestoUsado,
    IReadOnlyList<PosicionDelActa> Posiciones,
    int DiscrepanciasResueltas,
    int CasosLimiteResueltos);

/// <summary>Justificación de una postulación seleccionada al resolver un caso límite.</summary>
public sealed record JustificacionDeCasoLimite(Guid PostulacionId, string Justificacion);

/// <summary>Datos de la decisión de un caso límite resuelto (Tarea 5.3, §7.2).</summary>
public sealed record CasoLimiteDelComite(
    Guid CasoLimiteId,
    Guid CicloId,
    Guid ProgramaId,
    string Tipo,
    int? CuposEnDisputa,
    decimal? PresupuestoRestante,
    Guid DecisorId,
    string Rol,
    DateTimeOffset ResueltoEn,
    IReadOnlyList<Guid> Seleccionadas,
    string? JustificacionGeneral,
    IReadOnlyList<JustificacionDeCasoLimite> Justificaciones);

/// <summary>Lado de lectura (CQRS) de los documentos de auditoría del Área 2.</summary>
public interface ILecturaDeAuditoria
{
    /// <summary>Acta del ranking Emitido del ciclo, o null si no existe o sigue Preliminar.</summary>
    Task<ActaDelComite?> ObtenerActaDelComite(Guid cicloId, CancellationToken ct = default);

    /// <summary>Decisión de un caso límite resuelto, o null si no existe o sigue pendiente.</summary>
    Task<CasoLimiteDelComite?> ObtenerCasoLimiteResuelto(Guid casoLimiteId, CancellationToken ct = default);
}
