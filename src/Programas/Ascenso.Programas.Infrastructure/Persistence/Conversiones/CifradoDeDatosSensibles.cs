using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Domain.Universidades;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Programas.Infrastructure.Persistence.Conversiones;

/// <summary>
/// Cifrado en reposo de datos sensibles con AES-GCM (design HU-30, decisión 4). La clave sale de
/// <c>PROGRAMAS_CLAVE_CIFRADO</c> (Base64 de 32 bytes) y nunca está en el código: se configura al arrancar
/// (<see cref="DependencyInjection"/>) o en las pruebas. Formato guardado: <c>v1:</c> + Base64(nonce | cifrado | etiqueta).
/// </summary>
public static class CifradoDeDatosSensibles
{
    public const string ClaveDeConfiguracion = "PROGRAMAS_CLAVE_CIFRADO";
    private const string Prefijo = "v1:";
    private static byte[]? _clave;

    public static void ConfigurarDesde(string? claveBase64)
    {
        byte[] clave;
        try
        {
            clave = Convert.FromBase64String(claveBase64 ?? string.Empty);
        }
        catch (FormatException)
        {
            clave = [];
        }

        if (clave.Length != 32)
            throw new InvalidOperationException(
                $"Falta {ClaveDeConfiguracion} o no es una clave AES-256 válida (Base64 de 32 bytes). Ver .env.example.");
        _clave = clave;
    }

    public static string Cifrar(string texto)
    {
        var clave = Clave();
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var plano = Encoding.UTF8.GetBytes(texto);
        var cifrado = new byte[plano.Length];
        var etiqueta = new byte[AesGcm.TagByteSizes.MaxSize];
        using (var aes = new AesGcm(clave, etiqueta.Length))
            aes.Encrypt(nonce, plano, cifrado, etiqueta);
        return Prefijo + Convert.ToBase64String([.. nonce, .. cifrado, .. etiqueta]);
    }

    public static string Descifrar(string guardado)
    {
        if (!guardado.StartsWith(Prefijo, StringComparison.Ordinal))
            throw new InvalidOperationException("Dato cifrado con un formato desconocido.");
        var datos = Convert.FromBase64String(guardado[Prefijo.Length..]);
        var nonce = datos[..12];
        var etiqueta = datos[^16..];
        var cifrado = datos[12..^16];
        var plano = new byte[cifrado.Length];
        using (var aes = new AesGcm(Clave(), etiqueta.Length))
            aes.Decrypt(nonce, cifrado, etiqueta, plano);
        return Encoding.UTF8.GetString(plano);
    }

    private static byte[] Clave() => _clave
        ?? throw new InvalidOperationException($"El cifrado de datos sensibles no está configurado ({ClaveDeConfiguracion}).");
}

/// <summary>Datos bancarios de la universidad cifrados en una sola columna (nunca el número de cuenta en claro).</summary>
public static class DatosBancariosCifrados
{
    private sealed record Forma(string Banco, TipoDeCuenta TipoDeCuenta, string NumeroDeCuenta, string Titular);

    public static readonly ValueConverter<DatosBancariosDeLaUniversidad, string> Convertidor = new(
        datos => CifradoDeDatosSensibles.Cifrar(JsonSerializer.Serialize(
            new Forma(datos.Banco, datos.TipoDeCuenta, datos.NumeroDeCuenta, datos.Titular), (JsonSerializerOptions?)null)),
        guardado => Reconstruir(guardado));

    private static DatosBancariosDeLaUniversidad Reconstruir(string guardado)
    {
        var f = JsonSerializer.Deserialize<Forma>(CifradoDeDatosSensibles.Descifrar(guardado))!;
        return DatosBancariosDeLaUniversidad.Crear(f.Banco, f.TipoDeCuenta, f.NumeroDeCuenta, f.Titular).Valor;
    }
}
