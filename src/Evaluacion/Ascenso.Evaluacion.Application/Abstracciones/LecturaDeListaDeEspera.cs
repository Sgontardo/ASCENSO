using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>
/// Lado de lectura de la lista de espera (CQRS, AsNoTracking): la proyección que consulta el Coordinador
/// responsable con posición, postulante, puntaje, monto, estado y vigencia (HU-24 FA-4, RD-107).
/// </summary>
public interface ILecturaDeListaDeEspera
{
    /// <summary>
    /// La lista del ciclo con su estado calculado respecto de <paramref name="hoy"/> (Vigente, Vencida o Cerrada),
    /// o null si el ciclo todavía no tiene una lista conformada.
    /// </summary>
    Task<ListaDeEsperaDto?> Obtener(CicloId cicloId, DateOnly hoy, CancellationToken ct = default);
}
