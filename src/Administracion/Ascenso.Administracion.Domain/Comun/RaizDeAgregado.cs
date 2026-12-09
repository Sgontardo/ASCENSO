namespace Ascenso.Administracion.Domain.Comun;

/// <summary>
/// Base de las raíces de agregado: acumula los eventos de dominio registrados
/// hasta que la unidad de trabajo los confirma.
/// </summary>
public abstract class RaizDeAgregado
{
    private readonly List<IEventoDeDominio> _eventos = new();

    public IReadOnlyCollection<IEventoDeDominio> EventosPendientes => _eventos.AsReadOnly();

    protected void Registrar(IEventoDeDominio evento) => _eventos.Add(evento);

    public void LimpiarEventos() => _eventos.Clear();
}
