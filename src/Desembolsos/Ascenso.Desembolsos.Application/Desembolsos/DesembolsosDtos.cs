using Ascenso.Desembolsos.Application.Calendario;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>Fila de la lista de desembolsos Programados que el Administrador financiero puede confirmar.</summary>
public sealed record DesembolsoProgramadoDto(
    Guid DesembolsoId,
    Guid BecaId,
    Guid BecarioId,
    Guid? ProgramaId,
    decimal Monto,
    string Moneda,
    DateOnly FechaProgramada,
    string DestinatarioTipo,
    Guid DestinatarioId);

/// <summary>Respuesta de la confirmación: el desembolso Pagado y, si el pago fue parcial, el nuevo Programado.</summary>
public sealed record ConfirmacionDeDesembolsoDto(DesembolsoDto Pagado, DesembolsoDto? Diferencia);