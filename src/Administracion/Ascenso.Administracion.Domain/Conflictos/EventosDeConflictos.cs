using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Conflictos;

// Eventos de los conflictos de interés (docs/ddd/area-7/08-agregado-conflicto-de-interes.md). Los nombres de los
// campos son el lenguaje publicado que ya leen Programas (declaranteId, postulanteId) y Postulaciones.
// La explicación no viaja en los eventos: es un dato personal que se queda en el registro de Administración.

/// <summary>
/// Un Coordinador o un usuario de Dirección declaró un conflicto de interés con un postulante (HU-79). Las otras
/// áreas quitan el caso de sus bandejas; Comunicaciones avisa a la Dirección para asignar un responsable alterno.
/// </summary>
public sealed record ConflictoDeInteresDeclarado(
    ConflictoId ConflictoId,
    UsuarioId DeclaranteId,
    RolDelPersonal RolDelDeclarante,
    PersonaId PostulanteId,
    CausaDeConflicto Causa,
    Guid? OrigenId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// Se incorporó al registro único un conflicto que un Miembro del comité declaró en Evaluación (HU-17 FA-1,
/// HU-79 FA-5). Evaluación ya avisó a las demás áreas; este evento solo deja la evidencia en la bitácora.
/// </summary>
public sealed record ConflictoDelComiteConsolidado(
    ConflictoId ConflictoId,
    UsuarioId DeclaranteId,
    PersonaId PostulanteId,
    CausaDeConflicto Causa,
    Guid? OrigenId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>La Dirección asignó un responsable alterno; Comunicaciones le avisa (HU-79 paso 6).</summary>
public sealed record ResponsableReasignado(
    ResponsableAlternoId ResponsableAlternoId,
    ConflictoId ConflictoId,
    PersonaId PostulanteId,
    UsuarioId ResponsableOriginalId,
    UsuarioId AlternoId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
