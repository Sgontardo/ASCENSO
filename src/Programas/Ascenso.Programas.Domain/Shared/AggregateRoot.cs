namespace Ascenso.Programas.Domain.Shared;

/// <summary>
/// Clase base para agregados raíz. Gestiona la colección de eventos de dominio pendientes de despacho.
/// </summary>
public abstract class AggregateRoot
{
    private readonly List<DomainEvent> _eventos = new();

    public IReadOnlyCollection<DomainEvent> EventosDominio => _eventos.AsReadOnly();

    protected void Raise(DomainEvent evento) => _eventos.Add(evento);

    public void LimpiarEventos() => _eventos.Clear();
}
