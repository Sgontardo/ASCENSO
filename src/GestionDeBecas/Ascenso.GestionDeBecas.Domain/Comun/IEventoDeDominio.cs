namespace Ascenso.GestionDeBecas.Domain.Comun;

/// <summary>
/// Hecho del negocio ocurrido en un agregado. Se nombra en pasado y es inmutable.
/// </summary>
public interface IEventoDeDominio
{
    /// <summary>Identificador único del evento (para deduplicar entregas repetidas).</summary>
    Guid EventoId { get; }

    /// <summary>Fecha y hora en que ocurrió, tomada del reloj de la aplicación.</summary>
    DateTimeOffset OcurridoEn { get; }
}

/// <summary>Evento de dominio que registra el contexto de decisión para la bitácora inmutable (INV-BEC-12, RN-03).</summary>
public interface IEventoConDecision : IEventoDeDominio
{
    Guid AgregadoId { get; }
    ContextoDeDecision Decision { get; }
}

/// <summary>Base para los eventos de dominio del contexto de Gestión de la Beca.</summary>
public abstract record EventoDeDominio(DateTimeOffset OcurridoEn) : IEventoDeDominio
{
    public Guid EventoId { get; init; } = Guid.NewGuid();
}
