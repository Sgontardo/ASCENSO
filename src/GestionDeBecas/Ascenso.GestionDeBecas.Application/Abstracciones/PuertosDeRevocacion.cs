using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Application.Abstracciones;

public sealed record EmisionDeOtp(DateTimeOffset VenceEn);

public interface ILimiteDeValidacionesOtp
{
    bool Excedido(Guid actor);
}

public interface IServicioOtp
{
    Task<Result<EmisionDeOtp>> EmitirAsync(Guid actorId, string operacion, string huella, CancellationToken ct);
    Task<Result<ComprobanteOtp>> ValidarAsync(Guid actorId, string operacion, string huella, string codigo, CancellationToken ct);
}

public static class OtpErrors
{
    public const string CodigoServicioNoDisponible = "Otp.ServicioNoDisponible";

    public const string CodigoDemasiadasSolicitudes = "Otp.DemasiadasSolicitudes";

    public static Error DemasiadasSolicitudes() =>
        new(CodigoDemasiadasSolicitudes, "Demasiadas solicitudes de verificación. Intente más tarde.");

    public static Error SinCorreo() =>
        new("Otp.SinCorreo", "La cuenta no tiene correo para recibir el código.");

    public static Error Incorrecto(int intentosRestantes) =>
        new("Otp.Incorrecto", $"El código de verificación es incorrecto. Le quedan {intentosRestantes} intento(s).");

    public static Error Vencido() =>
        new("Otp.Vencido", "El código de verificación ha vencido. Reinicie la operación.");

    public static Error IntentosAgotados() =>
        new("Otp.IntentosAgotados", "Agotó los intentos permitidos para el código de verificación. Reinicie la operación.");

    public static Error YaUsado() =>
        new("Otp.YaUsado", "El código de verificación ya fue utilizado.");

    public static Error NoSolicitado() =>
        new("Otp.NoSolicitado", "No existe un código de verificación vigente para esta operación.");

    public static Error ServicioNoDisponible() =>
        new(CodigoServicioNoDisponible, "El servicio de verificación no está disponible. Intente de nuevo más tarde.");
}
