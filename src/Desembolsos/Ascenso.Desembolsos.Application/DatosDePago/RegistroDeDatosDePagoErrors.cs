using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public static class RegistroDeDatosDePagoErrors
{
    public static Error BecaNoPermiteRegistro(string estado) =>
        new("DatosDePago.BecaNoPermiteRegistro",
            $"La beca está {estado} y no permite registrar datos de pago. Solo se permite con la beca Otorgada o Activa.");
}
