using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>
/// Scoped. Los repositorios anotan aquí los agregados que agregan o modifican, y la unidad de trabajo
/// extrae sus eventos al confirmar (EF no rastrea agregados de dominio, solo filas).
/// </summary>
public sealed class RegistroDeAgregados
{
    private readonly List<RaizDeAgregado> _agregados = new();

    public void Anotar(RaizDeAgregado agregado)
    {
        if (!_agregados.Contains(agregado))
            _agregados.Add(agregado);
    }

    public IReadOnlyList<IEventoDeDominio> ExtraerEventos()
    {
        var eventos = _agregados.SelectMany(a => a.ExtraerEventos()).ToList();
        _agregados.Clear();
        return eventos;
    }
}
