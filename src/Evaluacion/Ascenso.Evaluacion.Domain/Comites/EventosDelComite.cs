using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Comites;

/// <summary>Un miembro quedó activo en el comité (nuevo o reincorporado, RD-37). Se notifica al miembro.</summary>
public sealed record MiembroAgregadoAlComite(
    ProgramaId ProgramaId,
    UsuarioId UsuarioId,
    TipoDeMiembro Tipo,
    bool EsReincorporacion,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// Un miembro quedó inactivo. Dispara la anulación de sus evaluaciones Asignadas o En borrador
/// del programa (RD-39) y la notificación de su retiro.
/// </summary>
public sealed record MiembroDesactivadoDelComite(
    ProgramaId ProgramaId,
    UsuarioId UsuarioId,
    bool EraJefatura,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Se designó la jefatura del comité, reemplazando a la anterior si la había (CA-14.3).</summary>
public sealed record JefaturaDelComiteDesignada(
    ProgramaId ProgramaId,
    UsuarioId UsuarioId,
    UsuarioId? JefaturaAnteriorId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
