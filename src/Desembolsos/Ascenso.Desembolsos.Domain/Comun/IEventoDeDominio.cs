namespace Ascenso.Desembolsos.Domain.Comun;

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

/// <summary>Base para los eventos de dominio del contexto de Desembolsos.</summary>
public abstract record EventoDeDominio(DateTimeOffset OcurridoEn) : IEventoDeDominio
{
    public Guid EventoId { get; init; } = Guid.NewGuid();
}
