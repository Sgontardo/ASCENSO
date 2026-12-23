using Ascenso.Reporteria.Domain.Indicadores;
using Ascenso.Reporteria.Domain.Institucional;

namespace Ascenso.Reporteria.Domain.Tests.Indicadores;

public class CalculadoraDelPanelTests
{
    private static readonly PeriodoInstitucional P2 = new("2026-2", new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31));
    private static readonly DateOnly EnP2 = new(2026, 8, 10);
    private static readonly Guid Programa = Guid.NewGuid();
    private static readonly Guid Ciclo = Guid.NewGuid();
    private static readonly Guid Ucv = Guid.NewGuid();

    private static IEnumerable<PostulacionDelPanel> Postulaciones(int cantidad, string estado, Guid? universidad = null, DateOnly? fecha = null) =>
        Enumerable.Range(0, cantidad).Select(_ => new PostulacionDelPanel(Guid.NewGuid(), Programa, Ciclo, universidad ?? Ucv, estado, fecha ?? EnP2));

    private static BecaDelPanel Beca(string estado, bool permanencia = false, bool compromiso = false, bool reporte = false) =>
        new(Guid.NewGuid(), Programa, Ucv, null, estado, new DateOnly(2026, 3, 1), null, permanencia, compromiso, reporte);

    private static PanelDeIndicadores Calcular(IEnumerable<PostulacionDelPanel>? postulaciones = null, IEnumerable<PresupuestoDelPanel>? presupuestos = null,
        IEnumerable<BecaDelPanel>? becas = null, FiltrosDelPanel? filtros = null) =>
        CalculadoraDelPanel.Calcular(new HechosDelPanel((postulaciones ?? []).ToList(), (presupuestos ?? []).ToList(), (becas ?? []).ToList()),
            filtros ?? new FiltrosDelPanel(null, null), P2);

    [Fact]
    public void PostulantesActivosPorCiclo_SoloRecibidaVerificacionYEvaluacion()
    {
        var panel = Calcular(Postulaciones(40, "Recibida").Concat(Postulaciones(25, "EnVerificacion")).Concat(Postulaciones(10, "EnEvaluacion"))
            .Concat(Postulaciones(15, "Otorgada")));

        panel.ActivosPorCiclo.Should().ContainSingle().Which.Should().Be(new ActivosDelCiclo(Ciclo, Programa, 75));
        panel.PostulantesActivos.Should().Be(75);
    }

    [Fact]
    public void CA_80_3_TasaDeAprobacionSinContarLasRetiradas()
    {
        var panel = Calcular(Postulaciones(4, "Otorgada").Concat(Postulaciones(5, "Rechazada")).Concat(Postulaciones(1, "NoElegible"))
            .Concat(Postulaciones(3, "Retirada")));

        (panel.Tasa.Otorgadas, panel.Tasa.ConDecisionFinal, panel.Tasa.Porcentaje).Should().Be((4, 10, 40m));
    }

    [Fact]
    public void Calcular_SinDecisiones_NoHayTasa()
    {
        Calcular(Postulaciones(2, "Recibida")).Tasa.Porcentaje.Should().BeNull();
    }

    [Fact]
    public void Calcular_Presupuesto_DevuelveElDisponible()
    {
        var panel = Calcular(presupuestos: new[] { new PresupuestoDelPanel(Programa, 100_000m, 60_000m, 25_000m) });

        var p = panel.Presupuesto.Should().ContainSingle().Subject;
        (p.Desembolsado, p.Comprometido, p.Disponible).Should().Be((25_000m, 60_000m, 40_000m));
    }

    [Fact]
    public void CA_80_4_RiesgoSoloConBecaActiva()
    {
        var activa = Beca("Activa", permanencia: true);
        var concluida = Beca("Concluida", permanencia: true);
        var revocada = Beca("Revocada", compromiso: true);
        var sinSenales = Beca("Activa");

        var panel = Calcular(becas: new[] { activa, concluida, revocada, sinSenales });

        panel.BecariosEnRiesgo.Should().ContainSingle().Which.BecaId.Should().Be(activa.BecaId);
        panel.BecariosEnRiesgo[0].Motivos.Should().Equal(CalculadoraDelPanel.MotivoPermanencia);
    }

    [Fact]
    public void Calcular_ReporteYCompromisoVencidos_MarcanBecariosEnRiesgo()
    {
        var panel = Calcular(becas: new[] { Beca("Otorgada", compromiso: true), Beca("Suspendida", reporte: true) });

        panel.BecariosEnRiesgo.SelectMany(b => b.Motivos).Should().BeEquivalentTo(CalculadoraDelPanel.MotivoCompromiso, CalculadoraDelPanel.MotivoReporte);
    }

    [Fact]
    public void FA_3_UniversidadSinDatos_TodoEnCero()
    {
        var panel = Calcular(Postulaciones(3, "Recibida"), new[] { new PresupuestoDelPanel(Programa, 1m, 0m, 0m) },
            new[] { Beca("Activa", permanencia: true) }, new FiltrosDelPanel(null, Guid.NewGuid()));

        panel.SinDatos.Should().BeTrue();
        panel.PostulantesActivos.Should().Be(0);
    }

    [Fact]
    public void Calcular_HechoFueraDelPeriodo_NoCuenta()
    {
        Calcular(Postulaciones(3, "Recibida", fecha: new DateOnly(2026, 2, 1))).PostulantesActivos.Should().Be(0);
    }
}
