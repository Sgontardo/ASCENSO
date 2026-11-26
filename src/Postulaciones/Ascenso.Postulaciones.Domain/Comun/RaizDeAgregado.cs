namespace Ascenso.Postulaciones.Domain.Comun;

public abstract class RaizDeAgregado<TId> where TId : notnull
{
    private readonly List<IEventoDeDominio> _eventos = new();

    public TId Id { get; protected set; } = default!;

    public IReadOnlyCollection<IEventoDeDominio> Eventos => _eventos.AsReadOnly();

    protected void AgregarEvento(IEventoDeDominio evento) => _eventos.Add(evento);

    public IReadOnlyCollection<IEventoDeDominio> ExtraerEventos()
    {
        var copia = _eventos.ToArray();
        _eventos.Clear();
        return copia;
    }
}
