using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>Un desembolso propuesto por el planificador o ajustado por el Administrador financiero; aún no es un Desembolso.</summary>
public sealed record DesembolsoPropuesto(Dinero Monto, DateOnly Fecha, Destinatario Destinatario);

/// <summary>A quién puede pagarse según la modalidad. La universidad es null si la beca no tiene universidad aliada.</summary>
public sealed record DestinosDePago(BecarioId BecarioId, UniversidadId? UniversidadId);

public static class PlanificacionErrors
{
    public static readonly Error SinUniversidadAliada =
        new("Planificacion.SinUniversidadAliada", "La beca no tiene universidad aliada para el pago directo.");

    public static readonly Error ModalidadNoSoportada =
        new("Planificacion.ModalidadNoSoportada", "No hay una estrategia para la modalidad indicada.");
}
