using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Abstracciones;

public sealed record DetencionFinanciera(Guid CalendarioId, Guid DesembolsoId, DateOnly FechaProgramada,
    decimal Monto, string Moneda);

public sealed record DesembolsosDetenidosPorSuspension(Guid SuspensionId, Guid BecaId, Guid ProgramaId,
    IReadOnlyList<DetencionFinanciera> Desembolsos);

/// <summary>Operaciones dentro de la transacción del comando. El bloqueo por beca cubre incluso una réplica ausente.</summary>
public interface IRepositorioDeSuspensiones
{
    Task BloquearAsync(BecaId becaId, CancellationToken ct);
    Task<IReadOnlyList<CalendarioDeDesembolsos>> CalendariosConBloqueoAsync(BecaId becaId, CancellationToken ct);
    Task GuardarAsync(CalendarioDeDesembolsos calendario, CancellationToken ct);
    void EncolarReanudaciones(DesembolsosReanudadosPorReactivacion resumen, DateTimeOffset instante);
    void EncolarCancelaciones(DesembolsosCanceladosPorFinDeBeca resumen, DateTimeOffset instante);
    void EncolarResumen(DesembolsosDetenidosPorSuspension resumen, DateTimeOffset instante);
    /// <summary>Inserción idempotente por eventoId.</summary>
    Task ConservarAsync(AplicarSuspensionDeBeca evento, CancellationToken ct);
    Task<IReadOnlyList<AplicarSuspensionDeBeca>> PendientesAsync(BecaId becaId, CancellationToken ct);
    Task RetirarAsync(Guid eventoId, CancellationToken ct);
}

public sealed record ReanudacionFinanciera(Guid CalendarioId, Guid DesembolsoId, DateOnly FechaAnterior,
    DateOnly FechaProgramada, decimal Monto, string Moneda);

public sealed record DesembolsosReanudadosPorReactivacion(Guid ReactivacionId, Guid BecaId, Guid ProgramaId,
    string PeriodoVigente, Guid PeriodoAcademicoId, IReadOnlyList<ReanudacionFinanciera> Desembolsos);

public sealed record CancelacionFinanciera(Guid CalendarioId, Guid DesembolsoId, string Periodo, decimal Monto, string Moneda);

public sealed record DesembolsosCanceladosPorFinDeBeca(Guid EventoDeFinDeBecaId, Guid BecaId, Guid ProgramaId,
    string Causa, IReadOnlyList<CancelacionFinanciera> Desembolsos);
