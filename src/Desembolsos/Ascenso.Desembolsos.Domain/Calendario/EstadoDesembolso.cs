namespace Ascenso.Desembolsos.Domain.Calendario;

public enum EstadoDesembolso
{
    Programado = 1,
    Pagado,
    Fallido,
    Devuelto,
    Detenido,
    Cancelado
}

public static class EstadoDesembolsoExtensions
{
    /// <summary>INV-CAL-01 (decisión 3): Programado, Detenido y Pagado cuentan contra el tope del periodo.</summary>
    public static bool CuentaEnElTope(this EstadoDesembolso estado) =>
        estado is EstadoDesembolso.Programado or EstadoDesembolso.Detenido or EstadoDesembolso.Pagado;

    /// <summary>
    /// Máquina de estados del desembolso (06-agregado-calendario-de-desembolsos.md, INV-CAL-07 e INV-CAL-08):
    /// un Fallido o Devuelto nunca vuelve a Programado ni pasa a Pagado; solo puede pasar a Cancelado.
    /// </summary>
    public static bool PuedePasarA(this EstadoDesembolso desde, EstadoDesembolso hacia) => (desde, hacia) switch
    {
        (EstadoDesembolso.Programado, EstadoDesembolso.Pagado) => true,
        (EstadoDesembolso.Programado, EstadoDesembolso.Fallido) => true,
        (EstadoDesembolso.Programado, EstadoDesembolso.Detenido) => true,
        (EstadoDesembolso.Programado, EstadoDesembolso.Cancelado) => true,
        (EstadoDesembolso.Pagado, EstadoDesembolso.Devuelto) => true,
        (EstadoDesembolso.Detenido, EstadoDesembolso.Programado) => true,
        (EstadoDesembolso.Detenido, EstadoDesembolso.Cancelado) => true,
        (EstadoDesembolso.Fallido, EstadoDesembolso.Cancelado) => true,
        (EstadoDesembolso.Devuelto, EstadoDesembolso.Cancelado) => true,
        _ => false
    };
}
