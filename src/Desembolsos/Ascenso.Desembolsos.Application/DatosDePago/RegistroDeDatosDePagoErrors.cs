using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public static class RegistroDeDatosDePagoErrors
{
    public static readonly Error NoRequeridos =
        new("DatosDePago.NoRequeridos",
            "Los desembolsos de esta beca se pagan directamente a la universidad aliada; no necesita registrar datos de pago propios.");

    public static Error BecaNoPermiteRegistro(string estado) =>
        new("DatosDePago.BecaNoPermiteRegistro",
            $"La beca está {estado} y no permite registrar datos de pago. Solo se permite con la beca Otorgada o Activa.");
}
