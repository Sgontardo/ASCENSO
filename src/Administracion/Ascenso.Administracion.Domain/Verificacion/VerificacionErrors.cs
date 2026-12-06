using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Verificacion;

/// <summary>
/// Códigos estables del contrato con Desembolsos (HU-41, HU-43): <c>ServicioOtpIdentidad</c> los traduce uno a uno.
/// </summary>
public static class VerificacionErrors
{
    public const string CodigoIncorrecto = "Otp.Incorrecto";
    public const string CodigoVencido = "Otp.Vencido";
    public const string CodigoIntentosAgotados = "Otp.IntentosAgotados";
    public const string CodigoYaUsado = "Otp.YaUsado";
    public const string CodigoNoSolicitado = "Otp.NoSolicitado";
    public const string CodigoDemasiadasSolicitudes = "Otp.DemasiadasSolicitudes";

    public static readonly Error ActorRequerido = Error.Validacion("Indique la persona que realiza la operación.");

    public static readonly Error OperacionInvalida = Error.Validacion(
        $"Indique la operación a verificar (hasta {CodigoDeVerificacion.LongitudMaximaDeOperacion} caracteres).");

    public static readonly Error HuellaInvalida = Error.Validacion(
        $"Indique la huella de la operación (hasta {CodigoDeVerificacion.LongitudMaximaDeHuella} caracteres).");

    public static readonly Error DemasiadasSolicitudes = new(CodigoDemasiadasSolicitudes,
        "Se pidieron demasiados códigos de verificación seguidos. Espere unos minutos antes de pedir otro.");

    public static readonly Error EnvioNoDisponible = new("Integracion.EnvioDeCodigoNoDisponible",
        "No se pudo enviar el código de verificación. Intente de nuevo más tarde.");

    public static readonly Error SinCorreo = new("Otp.SinCorreo",
        "La cuenta no tiene un correo registrado para recibir el código de verificación.");
}
