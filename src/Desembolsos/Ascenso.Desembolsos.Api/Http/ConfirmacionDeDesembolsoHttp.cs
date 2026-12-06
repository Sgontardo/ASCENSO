using Ascenso.Desembolsos.Application.Desembolsos;

namespace Ascenso.Desembolsos.Api.Http;

/// <summary>Datos del pago registrados al solicitar el código de verificación de un desembolso (HU-43, paso 1).</summary>
public sealed record SolicitudDeConfirmacionDeDesembolsoHttp(
    DateOnly? FechaDePago,
    decimal? Monto,
    string? Moneda,
    string? Metodo,
    string? Referencia,
    string? DestinatarioTipo,
    Guid? DestinatarioId,
    bool ConfirmaPagoParcial)
{
    public override string ToString() => nameof(SolicitudDeConfirmacionDeDesembolsoHttp);

    public SolicitarConfirmacionDeDesembolso AComando(Guid desembolsoId) => new(
        desembolsoId, FechaDePago, Monto, Moneda, Metodo, Referencia,
        DestinatarioTipo, DestinatarioId, ConfirmaPagoParcial);
}

/// <summary>Datos del pago y código de un solo uso para confirmar un desembolso (HU-43, paso 2).</summary>
public sealed record ConfirmacionDeDesembolsoHttp(
    DateOnly? FechaDePago,
    decimal? Monto,
    string? Moneda,
    string? Metodo,
    string? Referencia,
    string? DestinatarioTipo,
    Guid? DestinatarioId,
    bool ConfirmaPagoParcial,
    string? Codigo)
{
    public override string ToString() => nameof(ConfirmacionDeDesembolsoHttp);

    public ConfirmarDesembolso AComando(Guid desembolsoId) => new(
        desembolsoId, FechaDePago, Monto, Moneda, Metodo, Referencia,
        DestinatarioTipo, DestinatarioId, ConfirmaPagoParcial, Codigo ?? string.Empty);
}
