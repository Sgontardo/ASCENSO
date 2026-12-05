using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

internal static class DatosDePrueba
{
    public static readonly BecarioId Becario = BecarioId.Nuevo();
    public static readonly UniversidadId Universidad = UniversidadId.Nuevo();

    public static MontoAprobado Aprobado(decimal monto) =>
        MontoAprobado.Crear(
            Dinero.Crear(monto, "USD").Valor,
            PeriodoAcademico.Crear("2026-1").Valor).Valor;

    public static PeriodoDelCalendario Periodo(DateOnly inicio, DateOnly fin) =>
        PeriodoDelCalendario.Crear(PeriodoAcademico.Crear("2026-1").Valor, inicio, fin).Valor;

    /// <summary>Periodo estándar de 4 meses: 1-mar a 30-jun de 2026.</summary>
    public static PeriodoDelCalendario PeriodoDeCuatroMeses() =>
        Periodo(new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30));

    public static DestinosDePago Destinos(bool conUniversidad = true) =>
        new(Becario, conUniversidad ? Universidad : null);
}
