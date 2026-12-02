using Ascenso.Postulaciones.Domain.Comun;
using System.Security.Cryptography;

namespace Ascenso.Postulaciones.Domain.Postulaciones;

public enum EstadoDocumento { SinCargar, Cargado, Aprobado, Rechazado }

public sealed record ArchivoValidado(string NombreOriginal, string TipoMime, string Extension, long Tamano, string Sha256);
public sealed record VersionDocumento(int Numero, string NombreOriginal, string TipoMime, long Tamano,
    DateTimeOffset CargadaEn, EstadoDocumento Estado, bool Vigente,
    Guid? RevisorId = null, DateTimeOffset? RevisadaEn = null, string? MotivoRechazo = null);

public static class ValidadorArchivo
{
    private static readonly byte[] FirmaPng = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] FirmaJpg = [255, 216, 255];

    public static Error FormatoInvalido(int maximoMb) => Error.Validacion("Documento.FormatoNoPermitido",
        $"Selecciona un archivo PDF, JPG o PNG de hasta {maximoMb} MB. La extensión y el tipo deben coincidir con el contenido.");

    public static Error TamanoInvalido(int maximoMb) => Error.Validacion("Documento.TamanoNoPermitido",
        $"El archivo debe tener contenido y pesar como máximo {maximoMb} MB. Se admiten PDF, JPG y PNG.");

    public static async Task<Result<ArchivoValidado>> ValidarAsync(Stream archivo, string nombre, string tipoMime,
        int maximoMb, CancellationToken ct)
    {
        if (!archivo.CanSeek || archivo.Length <= 0 || archivo.Length > maximoMb * 1024L * 1024L)
            return TamanoInvalido(maximoMb);

        var cabecera = new byte[(int)Math.Min(archivo.Length, 8)];
        archivo.Position = 0;
        await archivo.ReadExactlyAsync(cabecera, ct);
        var nombreSeguro = Path.GetFileName(nombre.Replace('\\', '/'));
        var extension = Path.GetExtension(nombreSeguro).ToLowerInvariant();
        var contenido = Identificar(cabecera);
        if (nombreSeguro.Any(char.IsControl) || nombreSeguro.Length > 255 || contenido is null
            || !string.Equals(contenido, tipoMime.Trim(), StringComparison.OrdinalIgnoreCase)
            || !ExtensionCoincide(extension, contenido))
        {
            return FormatoInvalido(maximoMb);
        }

        archivo.Position = 0;
        var sha = await SHA256.HashDataAsync(archivo, ct);
        archivo.Position = 0;
        return new ArchivoValidado(nombreSeguro, contenido, extension == ".jpeg" ? ".jpg" : extension,
            archivo.Length, Convert.ToHexString(sha).ToLowerInvariant());
    }

    private static string? Identificar(ReadOnlySpan<byte> contenido) =>
        contenido.StartsWith("%PDF-"u8) ? "application/pdf" :
        contenido.StartsWith(FirmaJpg) ? "image/jpeg" :
        contenido.StartsWith(FirmaPng) ? "image/png" : null;

    private static bool ExtensionCoincide(string extension, string mime) => (mime, extension) switch
    {
        ("application/pdf", ".pdf") or ("image/jpeg", ".jpeg" or ".jpg") or ("image/png", ".png") => true,
        _ => false
    };
}

public static class PoliticaDeCargaDocumental
{
    public static Result Validar(EstadoPostulacion estado, bool dentroDeVentana, bool yaCargado)
    {
        if (!dentroDeVentana)
            return Result.Fallo(Error.ReglaDeNegocio("Documento.FueraDeVentana", "La convocatoria está fuera de la ventana de carga."));
        if (estado == EstadoPostulacion.Recibida && !yaCargado)
            return Result.Fallo(Error.ReglaDeNegocio("Documento.PrimeraCargaNoPermitida",
                "Después del envío solo puedes reemplazar documentos que ya cargaste."));
        if (estado is not (EstadoPostulacion.EnPreparacion or EstadoPostulacion.Recibida))
            return Result.Fallo(Error.ReglaDeNegocio("Documento.EstadoNoPermiteCarga", "La postulación no admite cambios de documentos."));
        return Result.Exito();
    }
}
