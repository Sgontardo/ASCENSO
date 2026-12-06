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
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;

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
