using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>Repositorio del agregado <see cref="ListaDeEspera"/> (1:1 con <see cref="CicloId"/>).</summary>
public interface IListaDeEsperaRepository
{
    Task<ListaDeEspera?> ObtenerDelCiclo(CicloId cicloId, CancellationToken ct = default);
    void Agregar(ListaDeEspera lista);

    /// <summary>
    /// Ciclos con lista abierta cuya fecha de vigencia ya llegó (<c>vigencia_hasta &lt;= hoy</c>), para el cierre
    /// automático por ciclo (HU-25, RD-105, RD-110).
    /// </summary>
    Task<IReadOnlyList<CicloId>> ObtenerCiclosConListaVencidaSinCerrar(DateOnly hoy, CancellationToken ct = default);
}

/// <summary>
/// Ejecuta el cierre de una lista vencida en un alcance propio (una transacción independiente por ciclo), como
/// actor <c>Sistema</c>, de modo que una falla parcial no impida cerrar los demás ciclos (HU-25 FA-3, RD-110).
/// La implementación vive en Infraestructura, que es quien conoce el alcance de DI.
/// </summary>
public interface IEjecutorDeCierreDeListaDeEspera
{
    Task<Result<ResultadoDeCierreDeListaDto>> EjecutarAsync(Guid cicloId, CancellationToken ct = default);
}
