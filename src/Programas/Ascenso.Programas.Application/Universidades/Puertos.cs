using System.Security.Cryptography;
using System.Text;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Application.Universidades;

/// <summary>Repositorio del agregado UniversidadAliada (HU-30).</summary>
public interface IUniversidadAliadaRepository
{
    Task AgregarAsync(UniversidadAliada universidad, CancellationToken ct = default);
    Task<UniversidadAliada?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Carga la universidad con un bloqueo hasta que se confirme el uso o la corrección del costo.</summary>
    Task<UniversidadAliada?> ObtenerParaCostoAsync(Guid id, CancellationToken ct = default);

    Task<UniversidadAliada?> ObtenerPorIdentificacionAsync(string identificacionNormalizada, CancellationToken ct = default);
    Task<IReadOnlyList<UniversidadAliada>> BuscarAsync(string? texto, CancellationToken ct = default);

    /// <summary>Universidades con convenio Vigente cuya fecha de fin es anterior a <paramref name="hoy"/> (CA-30.4).</summary>
    Task<IReadOnlyList<Guid>> ObtenerIdsConConvenioVencidoAsync(DateOnly hoy, CancellationToken ct = default);

    /// <summary>Documentos de auditoría (Tarea 5.3): convenio de universidad por su id, o null si no existe.</summary>
    Task<Convenio?> ObtenerConvenioPorIdAsync(Guid convenioId, CancellationToken ct = default);
}

/// <summary>Servicio de archivos de la Fundación (Firebase; RN-13, CA-30.5).</summary>
public interface IAlmacenDeDocumentos
{
    Task<ReferenciaDeArchivo> GuardarAsync(byte[] contenido, string nombre, string tipoMime, CancellationToken ct = default);
    Task<byte[]?> LeerAsync(string ruta, CancellationToken ct = default);
    Task EliminarAsync(string ruta, CancellationToken ct = default);
}

/// <summary>Programas cuya configuración incluye la universidad (para avisar al vencer su convenio, paso 8).</summary>
public interface IProgramasQueUsanUniversidad
{
    Task<IReadOnlyList<Guid>> ObtenerAsync(Guid universidadId, CancellationToken ct = default);
}

public sealed record EmisionDeOtp(DateTimeOffset VenceEn);

/// <summary>
/// Código de un solo uso ligado a una operación y a sus datos (RN-11; mismo contrato que la HU-41 del Área 4).
/// Lo provee Identidad y Acceso (Área 7). Solo se simula en desarrollo y pruebas sin URL de Administración.
/// </summary>
public interface IServicioOtp
{
    Task<Result<EmisionDeOtp>> EmitirAsync(Guid actorId, string proposito, string huella, CancellationToken ct = default);
    Task<Result<ComprobanteOtp>> ValidarAsync(Guid actorId, string proposito, string huella, string codigo, CancellationToken ct = default);
}

public static class OtpErrors
{
    public static readonly Error NoDisponible = new("Otp.NoDisponible", "Identidad no está disponible para verificar la operación.");
    public static readonly Error DemasiadasSolicitudes = new("Otp.DemasiadasSolicitudes", "Espere antes de solicitar otro código.");
    public static readonly Error SinCorreo = new("Otp.SinCorreo", "La cuenta no tiene correo para recibir el código.");
    public static readonly Error Incorrecto = new("Otp.Incorrecto", "El código de un solo uso no es correcto.");
    public static readonly Error Vencido = new("Otp.Vencido", "El código de un solo uso venció; solicite uno nuevo.");
    public static readonly Error IntentosAgotados = new("Otp.IntentosAgotados", "Se agotaron los intentos; solicite un código nuevo.");
    public static readonly Error YaUsado = new("Otp.YaUsado", "El código de un solo uso ya fue usado.");
    public static readonly Error NoSolicitado = new("Otp.NoSolicitado", "No hay un código pendiente para estos datos; solicite uno.");
}

/// <summary>
/// Huella SHA-256 de la operación de cambio de datos bancarios: universidad y datos nuevos. Si los datos cambian
/// entre la solicitud y la confirmación, el código no sirve (design HU-30, decisión 5).
/// </summary>
public static class HuellaDeDatosBancarios
{
    public static string De(Guid universidadId, DatosBancariosDto datos)
    {
        var numero = new string((datos.NumeroDeCuenta ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        var texto = string.Join('|', universidadId, datos.Banco?.Trim(), (int)datos.TipoDeCuenta, numero, datos.Titular?.Trim());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }
}
