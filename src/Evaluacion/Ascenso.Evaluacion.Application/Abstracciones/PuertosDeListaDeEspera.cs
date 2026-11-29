using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>Repositorio del agregado <see cref="ListaDeEspera"/> (1:1 con <see cref="CicloId"/>).</summary>
public interface IListaDeEsperaRepository
{
    Task<ListaDeEspera?> ObtenerDelCiclo(CicloId cicloId, CancellationToken ct = default);
    void Agregar(ListaDeEspera lista);
}
