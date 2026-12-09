namespace Ascenso.Administracion.Domain.Conflictos;

/// <summary>Causa del conflicto de interés (HU-79 paso 3, HU-17 FA-1): la misma lista en toda la plataforma.</summary>
public enum CausaDeConflicto
{
    Parentesco,
    RelacionAcademica,
    RelacionLaboral,
    RelacionPersonal,
    Otra
}

/// <summary>Rol con el que se declaró el conflicto, tal como lo tenía la persona en ese momento.</summary>
public enum RolDelPersonal
{
    Coordinador,
    Direccion,
    MiembroDelComite
}
