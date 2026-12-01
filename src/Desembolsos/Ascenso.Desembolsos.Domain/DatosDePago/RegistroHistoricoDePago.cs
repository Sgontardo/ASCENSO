namespace Ascenso.Desembolsos.Domain.DatosDePago;

/// <summary>Datos de pago que estuvieron vigentes entre dos instantes.</summary>
public sealed record RegistroHistoricoDePago(
    DatosBancarios Datos,
    bool TitularTerceroConfirmado,
    DateTimeOffset VigenteDesde,
    DateTimeOffset VigenteHasta);
