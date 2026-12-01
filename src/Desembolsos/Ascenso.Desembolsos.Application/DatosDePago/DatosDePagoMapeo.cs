using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Application.DatosDePago;

internal static class DatosDePagoMapeo
{
    public static DatosDePagoDto ADto(DatosDePagoDelBecario d) => new(
        d.Datos.Banco,
        d.Datos.TipoDeCuenta.ToString(),
        d.Datos.Enmascarado(),
        d.Datos.Titular.Nombre,
        d.Datos.Titular.Identificacion,
        d.TitularTerceroConfirmado,
        d.RegistradoEn);
}
