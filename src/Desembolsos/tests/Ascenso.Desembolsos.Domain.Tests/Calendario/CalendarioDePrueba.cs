using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

internal static class CalendarioDePrueba
{
    public static readonly BecaId Beca = BecaId.Nuevo();
    public static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);

    public static CondicionesParaProgramar Condiciones(
        EstadoDeBecaParaCalendario estado = EstadoDeBecaParaCalendario.Activa,
        bool compromisoExigido = false,
        bool compromisoAprobado = false,
        bool datosDePago = true) =>
        new(Beca, DatosDePrueba.Becario, estado, compromisoExigido, compromisoAprobado, datosDePago);

    public static DesembolsoPropuesto Propuesta(decimal monto, DateOnly fecha, bool aLaUniversidad = false) =>
        new(Dinero.Crear(monto, "USD").Valor, fecha,
            aLaUniversidad
                ? Destinatario.ParaUniversidad(DatosDePrueba.Universidad)
                : Destinatario.ParaBecario(DatosDePrueba.Becario));

    /// <summary>Calendario mensual de CA-42.1: 4 desembolsos de 300 (1-mar a 1-jun de 2026).</summary>
    public static IReadOnlyList<DesembolsoPropuesto> CuatroDe300() => new[]
    {
        Propuesta(300m, new DateOnly(2026, 3, 1)),
        Propuesta(300m, new DateOnly(2026, 4, 1)),
        Propuesta(300m, new DateOnly(2026, 5, 1)),
        Propuesta(300m, new DateOnly(2026, 6, 1))
    };

    /// <summary>Calendario de 1.200 ya existente, con desembolsos en los estados indicados (sin eventos pendientes).</summary>
    public static CalendarioDeDesembolsos Rehidratado(
        params (decimal Monto, EstadoDesembolso Estado)[] existentes)
    {
        var desembolsos = existentes.Select((e, i) => Desembolso.Reconstituir(
            DesembolsoId.Nuevo(),
            Dinero.Crear(e.Monto, "USD").Valor,
            new DateOnly(2026, 3, 1).AddMonths(i),
            Destinatario.ParaBecario(DatosDePrueba.Becario),
            e.Estado,
            null));

        return CalendarioDeDesembolsos.Reconstituir(
            CalendarioId.Nuevo(), Beca, DatosDePrueba.Becario,
            PeriodoAcademico.Crear("2026-1").Valor, ModalidadDePago.Mensual,
            Dinero.Crear(1200m, "USD").Valor, desembolsos);
    }
}
