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

/// <summary>Respuesta al resolver un desembolso Fallido o Devuelto (HU-44): nuevo desembolso o cancelación por fin de beca.</summary>
public sealed record ReprogramacionDeDesembolsoDto(
    DesembolsoDto Origen,
    DesembolsoDto? Nuevo,
    bool Cancelado);

/// <summary>Fila de la bandeja "Desembolsos por resolver" (HU-44 FA-5).</summary>
public sealed record DesembolsoPorResolverDto(
    Guid DesembolsoId,
    Guid BecaId,
    Guid BecarioId,
    Guid? ProgramaId,
    string Estado,
    decimal MontoPorResolver,
    string Moneda,
    DateOnly FechaProgramada,
    DateOnly FechaDelEvento,
    string Motivo,
    string? ReferenciaDevolucion,
    string DestinatarioTipo,
    Guid DestinatarioId);

/// <summary>Total neto desembolsado (Pagados menos Devueltos; los Fallidos no suman, CA-44.6).</summary>
public sealed record MontoDesembolsadoDto(decimal Monto, string Moneda);