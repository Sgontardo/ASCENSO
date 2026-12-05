using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

public static class MontoAprobadoErrors
{
    public static readonly Error NoPositivo =
        new("MontoAprobado.NoPositivo", "El monto aprobado del periodo debe ser mayor que cero.");
}

/// <summary>Monto aprobado de una beca para un periodo (lo entrega el Área 5 en BecaOtorgada / BecaActivada).</summary>
public sealed record MontoAprobado
{
    public Dinero Monto { get; }
    public PeriodoAcademico Periodo { get; }

    private MontoAprobado(Dinero monto, PeriodoAcademico periodo)
    {
        Monto = monto;
        Periodo = periodo;
    }

    public static Result<MontoAprobado> Crear(Dinero monto, PeriodoAcademico periodo)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        if (!monto.EsPositivo)
            return MontoAprobadoErrors.NoPositivo;

        return new MontoAprobado(monto, periodo);
    }
}
