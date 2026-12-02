using Ascenso.Desembolsos.Application.Abstracciones;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed record TitularDto(string Nombre, string Identificacion);

public sealed record RegistrarDatosDePago(
    Guid BecaId,
    string Banco,
    string TipoDeCuenta,
    string NumeroDeCuenta,
    TitularDto Titular,
    bool ConfirmaTitularTercero) : IComando<DatosDePagoDto>, IDatosBancariosEntrada
{
    // El ToString generado por el record imprimiría NumeroDeCuenta; lo sobrescribimos
    // para que ningún log ni mensaje de excepción pueda filtrarlo.
    public override string ToString() => nameof(RegistrarDatosDePago);
}
