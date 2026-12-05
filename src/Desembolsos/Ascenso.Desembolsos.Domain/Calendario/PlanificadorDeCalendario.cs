using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>
/// Servicio de dominio: propone el calendario eligiendo la estrategia por modalidad (OCP: una modalidad nueva
/// es una estrategia nueva, sin tocar esta clase). Dos estrategias para la misma modalidad lanzan al construirse.
/// </summary>
public sealed class PlanificadorDeCalendario
{
    private readonly IReadOnlyDictionary<ModalidadDePago, IEstrategiaDeCalendario> _estrategias;

    public PlanificadorDeCalendario(IEnumerable<IEstrategiaDeCalendario> estrategias) =>
        _estrategias = estrategias.ToDictionary(e => e.Modalidad);

    public Result<IReadOnlyList<DesembolsoPropuesto>> Proponer(
        ModalidadDePago modalidad, MontoAprobado aprobado, PeriodoDelCalendario periodo, DestinosDePago destinos) =>
        _estrategias.TryGetValue(modalidad, out var estrategia)
            ? estrategia.Proponer(aprobado, periodo, destinos)
            : PlanificacionErrors.ModalidadNoSoportada;
}
