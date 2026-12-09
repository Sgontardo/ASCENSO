using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;

namespace Ascenso.Administracion.Application.Conflictos;

/// <summary>Registro único de conflictos de interés (escritura).</summary>
public interface IConflictosDeInteresRepository
{
    Task<bool> ExisteAsync(UsuarioId declarante, PersonaId postulante, CancellationToken ct = default);
    void Agregar(ConflictoDeInteres conflicto);
}

/// <summary>Reasignaciones de responsable por conflicto de interés (escritura).</summary>
public interface IResponsablesAlternosRepository
{
    Task<ResponsableAlterno?> ObtenerAsync(ResponsableAlternoId id, CancellationToken ct = default);
    void Agregar(ResponsableAlterno reasignacion);
}

/// <summary>
/// Directorio del personal (Identidad y Acceso). Hasta que la gestión de usuarios (HU-75) lea Keycloak, solo hay
/// un directorio simulado para desarrollo; fuera de él no se puede verificar al alterno y no se asigna.
/// </summary>
public interface IDirectorioDePersonal
{
    /// <summary>Rol activo del usuario (Coordinador o Dirección); null si no está activo; error si no se pudo consultar.</summary>
    Task<Result<RolDelPersonal?>> RolActivoAsync(UsuarioId usuario, CancellationToken ct = default);
}

/// <summary>Lado de lectura de los conflictos (CQRS): sin seguimiento de cambios ni transacción.</summary>
public interface ILecturaDeConflictos
{
    Task<bool> TieneConflictoAsync(UsuarioId declarante, PersonaId postulante, CancellationToken ct = default);
    Task<IReadOnlyList<ConflictoDto>> DeclaradosPorAsync(UsuarioId declarante, CancellationToken ct = default);
    Task<IReadOnlyList<ResponsableAlternoDto>> ReasignacionesAsync(EstadoDeReasignacion? estado, CancellationToken ct = default);
}

/// <summary>Conflicto tal como lo ve quien lo declaró ("Mis conflictos declarados").</summary>
public sealed record ConflictoDto(
    Guid Id, Guid PostulanteId, CausaDeConflicto Causa, string Explicacion, RolDelPersonal RolDelDeclarante,
    DateTimeOffset DeclaradoEn, Guid? OrigenId);

/// <summary>Reasignación para la bandeja de la Dirección. No incluye la explicación del conflicto.</summary>
public sealed record ResponsableAlternoDto(
    Guid Id, Guid ConflictoId, Guid PostulanteId, Guid ResponsableOriginalId, RolDelPersonal RolDelOriginal,
    Guid? AlternoId, EstadoDeReasignacion Estado, DateTimeOffset CreadoEn, DateTimeOffset? AsignadoEn);

/// <summary>Respuesta del servicio abierto que consumen Evaluación y las demás áreas.</summary>
public sealed record TieneConflictoDto(bool TieneConflicto);

/// <summary>Resultado de declarar: el conflicto y, si aplica, la reasignación pendiente.</summary>
public sealed record ConflictoDeclaradoDto(Guid ConflictoId, Guid? ResponsableAlternoId);
