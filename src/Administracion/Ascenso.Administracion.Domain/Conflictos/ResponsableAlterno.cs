using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Conflictos;

public enum EstadoDeReasignacion
{
    PendienteDeAsignacion,
    Asignado
}

/// <summary>
/// Quién decide sobre un postulante cuando el responsable declaró un conflicto de interés (HU-79 pasos 6 y 7).
/// Nace pendiente con la declaración y la Dirección le asigna el alterno. Mientras no haya alterno, las decisiones
/// sobre ese postulante esperan (HU-79 FA-3).
/// </summary>
public sealed class ResponsableAlterno : RaizDeAgregado
{
    private ResponsableAlterno() { } // EF Core

    public ResponsableAlternoId Id { get; private set; }
    public ConflictoId ConflictoId { get; private set; }
    public PersonaId PostulanteId { get; private set; }
    public UsuarioId ResponsableOriginalId { get; private set; }
    public RolDelPersonal RolDelOriginal { get; private set; }
    public UsuarioId? AlternoId { get; private set; }
    public EstadoDeReasignacion Estado { get; private set; }
    public DateTimeOffset CreadoEn { get; private set; }
    public DateTimeOffset? AsignadoEn { get; private set; }

    /// <summary>Reasignación pendiente para un conflicto de un Coordinador o de la Dirección.</summary>
    public static ResponsableAlterno PendientePara(ConflictoDeInteres conflicto, DateTimeOffset ahora)
    {
        if (!conflicto.RequiereResponsableAlterno)
            throw new InvalidOperationException("Los conflictos del comité los reasigna Evaluación (HU-17).");

        return new ResponsableAlterno
        {
            Id = ResponsableAlternoId.Nuevo(),
            ConflictoId = conflicto.Id,
            PostulanteId = conflicto.PostulanteId,
            ResponsableOriginalId = conflicto.DeclaranteId,
            RolDelOriginal = conflicto.RolDelDeclarante,
            Estado = EstadoDeReasignacion.PendienteDeAsignacion,
            CreadoEn = ahora
        };
    }

    /// <summary>
    /// Asigna el alterno (HU-79 paso 6, FA-2): otro Coordinador o un usuario de Dirección, activo y sin conflicto
    /// con el postulante; si quien declaró es de Dirección, el alterno es otro usuario de Dirección.
    /// </summary>
    /// <param name="rolDelAlterno">Rol activo del alterno según el directorio; null si no está activo.</param>
    public Result Asignar(UsuarioId alterno, RolDelPersonal? rolDelAlterno, bool alternoTieneConflicto, DateTimeOffset ahora)
    {
        if (Estado == EstadoDeReasignacion.Asignado)
            return ConflictosErrors.YaAsignado;
        if (alterno == ResponsableOriginalId)
            return ConflictosErrors.AlternoEsElOriginal;
        if (rolDelAlterno is not (RolDelPersonal.Coordinador or RolDelPersonal.Direccion))
            return ConflictosErrors.AlternoNoDisponible;
        if (RolDelOriginal == RolDelPersonal.Direccion && rolDelAlterno != RolDelPersonal.Direccion)
            return ConflictosErrors.AlternoDebeSerDireccion;
        if (alternoTieneConflicto)
            return ConflictosErrors.AlternoConConflicto;

        AlternoId = alterno;
        Estado = EstadoDeReasignacion.Asignado;
        AsignadoEn = ahora;
        Registrar(new ResponsableReasignado(Id, ConflictoId, PostulanteId, ResponsableOriginalId, alterno, ahora));
        return Result.Exito();
    }
}
