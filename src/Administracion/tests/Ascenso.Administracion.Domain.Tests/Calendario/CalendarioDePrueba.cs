using Ascenso.Administracion.Domain.Calendario;

namespace Ascenso.Administracion.Domain.Tests.Calendario;

/// <summary>Ayudas para armar calendarios en un estado conocido.</summary>
internal static class CalendarioDePrueba
{
    public static readonly DateTimeOffset Ahora = new(2026, 7, 20, 12, 0, 0, TimeSpan.Zero);

    public static CodigoDePeriodo Codigo(string valor) => CodigoDePeriodo.Crear(valor).Valor;

    public static RangoDeFechas Rango(string inicio, string fin) =>
        RangoDeFechas.Crear(DateOnly.Parse(inicio), DateOnly.Parse(fin)).Valor;

    /// <summary>2026-1 Actual (01/02 al 31/07) y, si se pide, 2026-2 Futuro (15/08 al 15/12).</summary>
    public static CalendarioAcademico ConActual(bool conFuturo = false)
    {
        var calendario = CalendarioAcademico.Nuevo();
        calendario.CrearPeriodo(Codigo("2026-1"), Rango("2026-02-01", "2026-07-31"), new DateOnly(2026, 3, 1), Ahora);
        if (conFuturo)
            calendario.CrearPeriodo(Codigo("2026-2"), Rango("2026-08-15", "2026-12-15"), new DateOnly(2026, 3, 1), Ahora);
        calendario.LimpiarEventos();
        return calendario;
    }

    public static PeriodoAcademico Periodo(this CalendarioAcademico calendario, string codigo) =>
        calendario.Buscar(Codigo(codigo))!;
}
