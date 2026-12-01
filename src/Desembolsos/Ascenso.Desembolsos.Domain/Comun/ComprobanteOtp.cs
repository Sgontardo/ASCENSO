using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Domain.Comun;

/// <summary>
/// Prueba de que un OTP fue validado para una operación, un actor y unos datos concretos (huella).
/// Solo los adaptadores de IServicioOtp (Infrastructure, vía InternalsVisibleTo) pueden crearlo.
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

        return coincide ? Result.Exito() : Result.Fallo(DatosDePagoErrors.OtpRequerido());
    }
}
