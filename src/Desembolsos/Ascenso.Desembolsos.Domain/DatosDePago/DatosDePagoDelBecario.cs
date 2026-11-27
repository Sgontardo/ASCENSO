using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

/// <summary>Agregado de los datos de pago de un becario. Un solo registro por becario (INV-PAG-01).</summary>
public sealed class DatosDePagoDelBecario : RaizDeAgregado
{
    private DatosDePagoDelBecario(
        BecarioId becarioId, DatosBancarios datos, bool titularTerceroConfirmado, DateTimeOffset registradoEn)
    {
        BecarioId = becarioId;
        Datos = datos;
        TitularTerceroConfirmado = titularTerceroConfirmado;
        RegistradoEn = registradoEn;
    }

    public BecarioId BecarioId { get; }
    public DatosBancarios Datos { get; }
    public bool TitularTerceroConfirmado { get; }
    public DateTimeOffset RegistradoEn { get; }

    public static Result<DatosDePagoDelBecario> Registrar(
        BecarioId becarioId,
        string identificacionDelBecario,
        DatosBancarios datos,
        bool confirmaTitularTercero,
        DateTimeOffset ahora)
    {
        var esTercero = Normalizar(datos.Titular.Identificacion) != Normalizar(identificacionDelBecario);

        if (esTercero && !confirmaTitularTercero)
            return Result.Fallo<DatosDePagoDelBecario>(DatosDePagoErrors.TitularTerceroSinConfirmar());

        var terceroConfirmado = esTercero && confirmaTitularTercero;
        var agregado = new DatosDePagoDelBecario(becarioId, datos, terceroConfirmado, ahora);

        agregado.Registrar(new DatosDePagoRegistrados(
            becarioId, datos.UltimosCuatro(), terceroConfirmado, ahora));

        return Result.Exito(agregado);
    }

    private static string Normalizar(string identificacion) =>
        new string(identificacion.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    /// <summary>Reconstituye desde persistencia. No emite eventos.</summary>
    internal static DatosDePagoDelBecario Reconstituir(
        BecarioId becarioId, DatosBancarios datos, bool titularTerceroConfirmado, DateTimeOffset registradoEn) =>
        new(becarioId, datos, titularTerceroConfirmado, registradoEn);
}
