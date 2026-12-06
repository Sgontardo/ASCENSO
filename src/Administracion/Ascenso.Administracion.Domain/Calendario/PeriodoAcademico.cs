using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Calendario;

/// <summary>
/// Periodo académico: entidad interna del <see cref="CalendarioAcademico"/>. Solo el calendario cambia su estado
/// o sus fechas, porque las reglas cruzan periodos (sin solapamiento, un único Actual).
/// </summary>
public sealed class PeriodoAcademico
{
    private PeriodoAcademico() { } // EF Core

    internal PeriodoAcademico(PeriodoId id, CodigoDePeriodo codigo, RangoDeFechas rango, EstadoDePeriodo estado)
    {
        Id = id;
        Codigo = codigo;
        Rango = rango;
        Estado = estado;
    }

    public PeriodoId Id { get; private set; }
    public CodigoDePeriodo Codigo { get; private set; } = null!;
    public RangoDeFechas Rango { get; private set; } = null!;
    public EstadoDePeriodo Estado { get; private set; }

    internal void CambiarFechas(RangoDeFechas rango) => Rango = rango;
    internal void PasarAActual() => Estado = EstadoDePeriodo.Actual;
    internal void PasarAAnterior() => Estado = EstadoDePeriodo.Anterior;
}
