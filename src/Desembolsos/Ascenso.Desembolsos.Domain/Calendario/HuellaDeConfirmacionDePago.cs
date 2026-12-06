using System.Security.Cryptography;
using System.Text;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>
/// Huella determinista (SHA-256 en hex) de una confirmación de pago. Liga el OTP al desembolso, a los datos del pago
/// y a la decisión sobre el pago parcial: si cambia algo entre solicitar y confirmar, el código deja de servir.
/// </summary>
public static class HuellaDeConfirmacionDePago
{
    public static string Calcular(DesembolsoId desembolsoId, DatosDelPago pago, bool confirmaPagoParcial)
    {
        ArgumentNullException.ThrowIfNull(pago);

        var canonico = string.Join('\u001F',
            desembolsoId.Valor.ToString("N"), pago.Canonico(), confirmaPagoParcial ? "1" : "0");

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonico)));
    }
}