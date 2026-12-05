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
