namespace Ascenso.GestionDeBecas.Domain.Comun;

public static class ComprobanteOtpErrors
{
    public static readonly Error OtpRequerido =
        new("Otp.Requerido", "Se requiere un código de verificación válido para esta operación.");
}

/// <summary>
/// Prueba de que un OTP fue validado para una operación, un actor y unos datos concretos (huella).
/// Solo los adaptadores de OTP (Infrastructure, vía InternalsVisibleTo) pueden crearlo.
/// Shared Kernel: misma firma que <c>Ascenso.Desembolsos.Domain.Comun.ComprobanteOtp</c> (decisión 10).
/// </summary>
public sealed record ComprobanteOtp
{
    internal ComprobanteOtp(string operacion, Guid actorId, string huella, DateTimeOffset validadoEn)
    {
        Operacion = operacion;
        ActorId = actorId;
        Huella = huella;
        ValidadoEn = validadoEn;
    }

    public string Operacion { get; }
    public Guid ActorId { get; }
    public string Huella { get; }
    public DateTimeOffset ValidadoEn { get; }

    /// <summary>La huella es obligatoria: un comprobante sin ligar a datos concretos no sirve.</summary>
    public Result Exigir(string operacionEsperada, Guid actorEsperado, string huellaEsperada)
    {
        var coincide =
            actorEsperado != Guid.Empty
            && !string.IsNullOrWhiteSpace(operacionEsperada)
            && !string.IsNullOrWhiteSpace(huellaEsperada)
            && !string.IsNullOrWhiteSpace(Huella)
            && ActorId == actorEsperado
            && string.Equals(Operacion, operacionEsperada, StringComparison.Ordinal)
            && string.Equals(Huella, huellaEsperada, StringComparison.Ordinal);

        return coincide ? Result.Exito() : Result.Fallo(ComprobanteOtpErrors.OtpRequerido);
    }
}
