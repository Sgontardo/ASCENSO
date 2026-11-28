namespace Ascenso.Programas.Domain.Shared;

/// <summary>
/// Clase base para eventos de dominio. Contiene actor, fecha/hora y datos de trazabilidad (RN-03).
/// </summary>
public abstract record DomainEvent(DateTimeOffset OcurridoEn);
