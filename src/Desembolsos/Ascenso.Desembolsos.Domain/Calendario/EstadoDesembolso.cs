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
}
