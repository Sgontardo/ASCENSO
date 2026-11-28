using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public interface ICifradorDeDatos
{
    string Cifrar(string textoPlano);
    string Descifrar(string textoCifrado);
}

/// <summary>
/// Cifra en reposo los datos socioeconómicos con AES-256-GCM (D-A1-05). La clave se toma de
/// <c>POSTULACIONES_CLAVE_CIFRADO</c> (32 bytes en Base64). El texto cifrado lleva el prefijo
/// <c>v1.</c> y contiene nonce + etiqueta + ciphertext, para poder rotar el formato en el futuro.
/// </summary>
public sealed class CifradorAesGcm : ICifradorDeDatos
{
    public const string ClaveDeConfiguracion = "POSTULACIONES_CLAVE_CIFRADO";

    private const string Prefijo = "v1.";
    private const int TamanoNonce = 12;
    private const int TamanoEtiqueta = 16;
    private const int TamanoClave = 32;

    private readonly byte[] _clave;

    public CifradorAesGcm(byte[] clave)
    {
        if (clave.Length != TamanoClave)
            throw new ArgumentException("La clave de cifrado debe tener 32 bytes (AES-256).", nameof(clave));

        _clave = clave;
    }

    /// <summary>Clave fija o efímera para Development/Testing cuando no hay clave configurada.</summary>
    public static CifradorAesGcm ConClaveEfimera() =>
        new(RandomNumberGenerator.GetBytes(TamanoClave));

    public static CifradorAesGcm DesdeConfiguracion(IConfiguration configuracion, bool permitirClaveEfimera)
    {
        var valor = configuracion[ClaveDeConfiguracion];
        if (string.IsNullOrWhiteSpace(valor))
        {
            if (permitirClaveEfimera)
                return ConClaveEfimera();

            throw new InvalidOperationException(
                $"Falta la variable de entorno {ClaveDeConfiguracion} con la clave AES-256 en Base64 " +
                "(ver .env.example). Solo en desarrollo o pruebas puede omitirse.");
        }

        byte[] clave;
        try
        {
            clave = Convert.FromBase64String(valor.Trim());
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException(
                $"{ClaveDeConfiguracion} debe ser una clave de 32 bytes codificada en Base64.", ex);
        }

        if (clave.Length != TamanoClave)
            throw new InvalidOperationException(
                $"{ClaveDeConfiguracion} debe decodificar exactamente 32 bytes (AES-256).");

        return new CifradorAesGcm(clave);
    }

    public string Cifrar(string textoPlano)
    {
        ArgumentNullException.ThrowIfNull(textoPlano);

        var nonce = RandomNumberGenerator.GetBytes(TamanoNonce);
        var plano = Encoding.UTF8.GetBytes(textoPlano);
        var cifrado = new byte[plano.Length];
        var etiqueta = new byte[TamanoEtiqueta];

        using (var aes = new AesGcm(_clave, TamanoEtiqueta))
        {
            aes.Encrypt(nonce, plano, cifrado, etiqueta);
        }

        var salida = new byte[TamanoNonce + TamanoEtiqueta + cifrado.Length];
        Buffer.BlockCopy(nonce, 0, salida, 0, TamanoNonce);
        Buffer.BlockCopy(etiqueta, 0, salida, TamanoNonce, TamanoEtiqueta);
        Buffer.BlockCopy(cifrado, 0, salida, TamanoNonce + TamanoEtiqueta, cifrado.Length);

        return Prefijo + Convert.ToBase64String(salida);
    }

    public string Descifrar(string textoCifrado)
    {
        ArgumentNullException.ThrowIfNull(textoCifrado);

        if (!textoCifrado.StartsWith(Prefijo, StringComparison.Ordinal))
            throw new InvalidOperationException("El valor cifrado no tiene el formato esperado.");

        var salida = Convert.FromBase64String(textoCifrado[Prefijo.Length..]);
        if (salida.Length < TamanoNonce + TamanoEtiqueta)
            throw new InvalidOperationException("El valor cifrado está incompleto.");

        var nonce = salida.AsSpan(0, TamanoNonce);
        var etiqueta = salida.AsSpan(TamanoNonce, TamanoEtiqueta);
        var cifrado = salida.AsSpan(TamanoNonce + TamanoEtiqueta);
        var plano = new byte[cifrado.Length];

        using (var aes = new AesGcm(_clave, TamanoEtiqueta))
        {
            aes.Decrypt(nonce, cifrado, etiqueta, plano);
        }

        return Encoding.UTF8.GetString(plano);
    }
}
