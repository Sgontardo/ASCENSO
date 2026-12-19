using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

public sealed record CalendarioDeDesembolsosProgramado(
    BecaId BecaId,
    BecarioId BecarioId,
    string Periodo,
    string Modalidad,
    decimal MontoTotal,
    string Moneda,
    int CantidadDeDesembolsos,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

public sealed record DesembolsoDetenido(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

public sealed record DesembolsoProgramado(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    decimal Monto,
    string Moneda,
    DateOnly Fecha,
    string DestinatarioTipo,
    Guid DestinatarioId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

/// <summary>Pide al Área 6 que avise al becario que debe registrar sus datos de pago (HU-42 FA-3).</summary>
public sealed record BecarioDebeRegistrarDatosDePago(
    BecaId BecaId,
    BecarioId BecarioId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

/// <summary>
/// HU-43: el pago quedó confirmado. El Área 3 lo consume para trasladar el monto de comprometido a desembolsado.
/// No lleva datos bancarios: la cuenta destino solo viaja enmascarada (últimos 4 dígitos, CA-41.6).
/// </summary>
public sealed record DesembolsoPagado(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    decimal Monto,
    string Moneda,
    string Referencia,
    string DestinatarioTipo,
    Guid DestinatarioId,
    string? CuentaDestinoEnmascarada,
    UsuarioId ConfirmadoPor,
    DateTimeOffset OcurridoEn,
    string? Periodo = null) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

/// <summary>
/// HU-43 decisión 4: un desembolso se confirmó después de que la beca pasó a Suspendida, Revocada o Concluida.
/// No revierte el pago (la transferencia ya ocurrió); alerta al Administrador financiero para su conciliación.
/// </summary>
public sealed record PagoPosteriorAlCambioDeEstado(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    decimal Monto,
    string Moneda,
    string EstadoDeLaBeca,
    DateTimeOffset InstanteDelCambio,
    DateTimeOffset ConfirmadoEn,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

/// <summary>HU-44 FA-1: un desembolso Programado pasó a Fallido. Notifica al Becario para verificar sus datos de pago.</summary>
public sealed record DesembolsoFallido(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    decimal Monto,
    string Moneda,
    DateOnly Fecha,
    string Motivo,
    string AccionEsperada,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

/// <summary>
/// HU-44: un desembolso Pagado regresó total o parcialmente. El Área 3 revierte el monto devuelto de desembolsado a
/// comprometido y actualiza el historial; el Área 6 pide al Becario verificar sus datos de pago.
/// </summary>
public sealed record DesembolsoDevuelto(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    decimal MontoDevuelto,
    string Moneda,
    DateOnly Fecha,
    string Motivo,
    string Referencia,
    string AccionEsperada,
    DateTimeOffset OcurridoEn,
    string? Periodo = null) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

/// <summary>HU-44: un desembolso Fallido o Devuelto se resolvió creando uno nuevo que lo referencia (RD-14).</summary>
public sealed record DesembolsoReprogramado(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    DesembolsoId DesembolsoOrigenId,
    decimal Monto,
    string Moneda,
    DateOnly FechaProgramada,
    string Estado,
    string DestinatarioTipo,
    Guid DestinatarioId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

/// <summary>
/// HU-44 / HU-47 / HU-48: un desembolso pendiente pasó a Cancelado. El Área 3 lo consume para liberar el comprometido.
/// </summary>
public sealed record DesembolsoCancelado(
    BecaId BecaId,
    BecarioId BecarioId,
    DesembolsoId DesembolsoId,
    decimal Monto,
    string Moneda,
    string Causa,
    DateTimeOffset OcurridoEn,
    string? Periodo = null) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

public sealed record DesembolsoReanudado(BecaId BecaId, BecarioId BecarioId, DesembolsoId DesembolsoId,
    decimal Monto, string Moneda, DateOnly FechaAnterior, DateOnly FechaProgramada, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn), IEventoDeBecario;
