namespace Ascenso.Desembolsos.Application.DatosDePago;

/// <summary>Única forma en que sale un dato de pago: sin el número completo (CA-40.4).</summary>
public sealed record DatosDePagoDto(
    string Banco,
    string TipoDeCuenta,
    string NumeroEnmascarado,
    string TitularNombre,
    string TitularIdentificacion,
    bool TitularTerceroConfirmado,
    DateTimeOffset RegistradoEn);
