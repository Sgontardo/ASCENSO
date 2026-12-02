using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

/// <summary>
/// Huella determinista (SHA-256 en hex) de los datos de una modificación. Liga el OTP a esos datos:
/// si cambia cualquier campo entre solicitar y confirmar, el código deja de servir.
/// Única fuente de verdad: la usan Solicitar, Confirmar y el agregado.
/// </summary>
public static class HuellaDeModificacion
{
    public static string Calcular(BecarioId becarioId, DatosBancarios datos, bool confirmaTitularTercero)
    {
        var canonico = string.Join('\u001F',
            becarioId.Valor.ToString("N"),
            datos.Banco.Trim().ToUpperInvariant(),
            ((int)datos.TipoDeCuenta).ToString(CultureInfo.InvariantCulture),
            datos.Numero,
            datos.Titular.Nombre.Trim().ToUpperInvariant(),
            Identificacion.Normalizar(datos.Titular.Identificacion),
            confirmaTitularTercero ? "1" : "0");

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonico)));
    }
}
