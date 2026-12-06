using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Calendario;

/// <summary>Fechas de inicio y fin de un periodo (ambas incluidas). El inicio es anterior al fin.</summary>
public sealed record RangoDeFechas
{
    private RangoDeFechas(DateOnly inicio, DateOnly fin)
    {
        Inicio = inicio;
        Fin = fin;
    }

    public DateOnly Inicio { get; }
    public DateOnly Fin { get; }

    public static Result<RangoDeFechas> Crear(DateOnly inicio, DateOnly fin) =>
        inicio < fin ? new RangoDeFechas(inicio, fin) : CalendarioErrors.FechasInvertidas;

    /// <summary>Dos rangos se solapan si comparten al menos un día.</summary>
    public bool SeSolapaCon(RangoDeFechas otro) => Inicio <= otro.Fin && otro.Inicio <= Fin;

    public bool Contiene(DateOnly fecha) => Inicio <= fecha && fecha <= Fin;
}
