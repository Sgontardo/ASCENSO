namespace Ascenso.Desembolsos.Domain.Comun;

/// <summary>Periodo con sus fechas, tal como lo entrega Calendario Académico (Área 7). Fechas de calendario, sin hora.</summary>
public sealed record PeriodoDelCalendario
{
    public PeriodoAcademico Codigo { get; }
    public DateOnly FechaInicio { get; }
    public DateOnly FechaFin { get; }

    private PeriodoDelCalendario(PeriodoAcademico codigo, DateOnly fechaInicio, DateOnly fechaFin)
    {
        Codigo = codigo;
        FechaInicio = fechaInicio;
        FechaFin = fechaFin;
    }

    public static Result<PeriodoDelCalendario> Crear(PeriodoAcademico codigo, DateOnly fechaInicio, DateOnly fechaFin)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        if (fechaFin < fechaInicio)
            return PeriodoErrors.FechasInvalidas;

        return new PeriodoDelCalendario(codigo, fechaInicio, fechaFin);
    }

    /// <summary>Los extremos cuentan como dentro del periodo.</summary>
    public bool Contiene(DateOnly fecha) => fecha >= FechaInicio && fecha <= FechaFin;
}
