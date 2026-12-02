using Ascenso.Desembolsos.Application.DatosDePago;

namespace Ascenso.Desembolsos.Api.Http;

/// <summary>
/// Contrato HTTP de la modificación. No lleva ComoFinanzas ni BecarioIdObjetivo: los fija la ruta,
/// y si el cuerpo los trae, System.Text.Json los ignora.
/// </summary>
public sealed record SolicitudDeModificacionHttp(
    string? Banco,
    string? TipoDeCuenta,
    string? NumeroDeCuenta,
    TitularDto? Titular,
    bool ConfirmaTitularTercero)
{
    public override string ToString() => nameof(SolicitudDeModificacionHttp);

    public SolicitarModificacionDeDatosDePago AComando(bool comoFinanzas, Guid? becarioIdObjetivo) => new(
        comoFinanzas, becarioIdObjetivo,
        Banco ?? string.Empty, TipoDeCuenta ?? string.Empty, NumeroDeCuenta ?? string.Empty,
        Titular ?? new TitularDto(string.Empty, string.Empty), ConfirmaTitularTercero);
}

public sealed record ConfirmacionDeModificacionHttp(
    string? Banco,
    string? TipoDeCuenta,
    string? NumeroDeCuenta,
    TitularDto? Titular,
    bool ConfirmaTitularTercero,
    string? Codigo)
{
    public override string ToString() => nameof(ConfirmacionDeModificacionHttp);

    public ConfirmarModificacionDeDatosDePago AComando(bool comoFinanzas, Guid? becarioIdObjetivo) => new(
        comoFinanzas, becarioIdObjetivo,
        Banco ?? string.Empty, TipoDeCuenta ?? string.Empty, NumeroDeCuenta ?? string.Empty,
        Titular ?? new TitularDto(string.Empty, string.Empty), ConfirmaTitularTercero,
        Codigo ?? string.Empty);
}
