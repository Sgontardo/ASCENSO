using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

public static class DatosDePagoErrors
{
    public static Error DatosIncompletos(string campo) =>
        new("DatosDePago.DatosIncompletos", $"Falta el campo obligatorio: {campo}.");

    public static Error FormatoDeCuentaInvalido() =>
        new("DatosDePago.FormatoDeCuentaInvalido",
            "El número de cuenta no tiene la longitud o el formato que exige el banco.");

    public static Error TitularTerceroSinConfirmar() =>
        new("DatosDePago.TitularTerceroSinConfirmar",
            "El titular no es el becario: debe confirmar expresamente que la cuenta pertenece a un tercero.");

    public static Error YaRegistrados() =>
        new("DatosDePago.YaRegistrados",
            "Ya existen datos de pago registrados. Para cambiarlos use la modificación con código de un solo uso.");

    public static Error OtpRequerido() =>
        new("DatosDePago.OtpRequerido",
            "Se requiere un código de verificación válido para esta operación.");

    // Singular a propósito: ResultadoHttp mapea a 404 lo que termina en "NoEncontrado".
    public static Error NoEncontrado() =>
        new("DatosDePago.NoEncontrado",
            "El becario no tiene datos de pago registrados.");

    public static Error SinCambios() =>
        new("DatosDePago.SinCambios",
            "Los datos nuevos son iguales a los vigentes.");
}
