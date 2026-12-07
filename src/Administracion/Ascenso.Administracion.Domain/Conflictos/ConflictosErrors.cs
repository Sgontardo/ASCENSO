using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Conflictos;

/// <summary>Errores esperados de los conflictos de interés (HU-79), con códigos estables.</summary>
public static class ConflictosErrors
{
    public static readonly Error PostulanteRequerido = new("Validacion.Postulante",
        "Indique el postulante con el que tiene el conflicto de interés.");

    public static readonly Error CausaInvalida = new("Validacion.CausaDeConflicto",
        "Seleccione la causa del conflicto: Parentesco, RelacionAcademica, RelacionLaboral, RelacionPersonal u Otra.");

    public static readonly Error ExplicacionRequerida = new("Validacion.Explicacion",
        "Explique brevemente el conflicto de interés.");

    public static readonly Error ExplicacionMuyLarga = new("Validacion.Explicacion",
        $"La explicación admite hasta {ConflictoDeInteres.LongitudMaximaDeExplicacion} caracteres.");

    public static readonly Error YaDeclarado = new("Conflictos.YaDeclarado",
        "Ya declaró un conflicto de interés con este postulante; sigue vigente y no se puede modificar.");

    public static readonly Error ResponsableAlternoNoEncontrado = new("Conflictos.ResponsableAlternoNoEncontrado",
        "No existe esa reasignación de responsable.");

    public static readonly Error YaAsignado = new("Conflictos.ResponsableYaAsignado",
        "Esta reasignación ya tiene un responsable alterno.");

    public static readonly Error AlternoEsElOriginal = new("Conflictos.AlternoEsElOriginal",
        "El responsable alterno no puede ser la misma persona que declaró el conflicto.");

    public static readonly Error AlternoNoDisponible = new("Conflictos.AlternoNoDisponible",
        "El responsable alterno debe ser un Coordinador o un usuario de Dirección activo.");

    public static readonly Error AlternoDebeSerDireccion = new("Conflictos.AlternoDebeSerDireccion",
        "El conflicto lo declaró un usuario de Dirección: el alterno debe ser otro usuario de Dirección.");

    public static readonly Error AlternoConConflicto = new("Conflictos.AlternoConConflicto",
        "El responsable alterno también tiene un conflicto de interés con este postulante.");
}
