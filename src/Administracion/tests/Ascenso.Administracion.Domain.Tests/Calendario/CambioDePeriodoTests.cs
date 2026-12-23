using Ascenso.Administracion.Domain.Calendario;
using static Ascenso.Administracion.Domain.Tests.Calendario.CalendarioDePrueba;

namespace Ascenso.Administracion.Domain.Tests.Calendario;

public class CambioDePeriodoTests
{
    [Fact]
    public void CA_78_3_AlLlegarLaFechaDeInicio_ElFuturoQuedaActualYElAnteriorAnterior()
    {
        var calendario = ConActual(conFuturo: true);

        var cambio = calendario.ActivarPeriodosQueInician(new DateOnly(2026, 8, 15), Ahora);

        cambio.Should().BeTrue();
        calendario.Periodo("2026-2").Estado.Should().Be(EstadoDePeriodo.Actual);
        calendario.Periodo("2026-1").Estado.Should().Be(EstadoDePeriodo.Anterior);
        calendario.Periodos.Count(p => p.Estado == EstadoDePeriodo.Actual).Should().Be(1);
        var evento = calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<PeriodoActualCambiado>().Subject;
        evento.Anterior.Should().Be("2026-1");
        evento.Actual.Should().Be("2026-2");
        evento.Anticipado.Should().BeFalse();
    }

    [Fact]
    public void AntesDeLaFechaDeInicio_NoCambiaNada()
    {
        var calendario = ConActual(conFuturo: true);

        calendario.ActivarPeriodosQueInician(new DateOnly(2026, 8, 14), Ahora).Should().BeFalse();

        calendario.Actual!.Codigo.Valor.Should().Be("2026-1");
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void SiElProcesoEstuvoDetenido_QuedaActualElMasRecienteYLosDemasAnteriores()
    {
        var calendario = ConActual(conFuturo: true);
        calendario.CrearPeriodo(Codigo("2027-1"), Rango("2027-02-01", "2027-07-31"), new DateOnly(2026, 3, 1), Ahora);

        calendario.ActivarPeriodosQueInician(new DateOnly(2027, 2, 3), Ahora);

        calendario.Actual!.Codigo.Valor.Should().Be("2027-1");
        calendario.Periodo("2026-2").Estado.Should().Be(EstadoDePeriodo.Anterior);
        calendario.Periodos.Count(p => p.Estado == EstadoDePeriodo.Actual).Should().Be(1);
    }

    [Fact]
    public void FA_2_AdelantarElPeriodoConJustificacion_AplicaLasMismasReglas()
    {
        var calendario = ConActual(conFuturo: true);

        var resultado = calendario.ActivarAnticipadamente(
            Codigo("2026-2"), "inicio adelantado por la universidad", Ahora);

        resultado.EsExito.Should().BeTrue();
        calendario.Actual!.Codigo.Valor.Should().Be("2026-2");
        calendario.Periodo("2026-1").Estado.Should().Be(EstadoDePeriodo.Anterior);
        var evento = calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<PeriodoActualCambiado>().Subject;
        evento.Anticipado.Should().BeTrue();
        evento.Justificacion.Should().Be("inicio adelantado por la universidad");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FA_2_SinJustificacion_SeRechaza(string? justificacion)
    {
        var calendario = ConActual(conFuturo: true);

        calendario.ActivarAnticipadamente(Codigo("2026-2"), justificacion, Ahora).Error
            .Should().Be(CalendarioErrors.JustificacionRequerida);
        calendario.Actual!.Codigo.Valor.Should().Be("2026-1");
    }

    [Fact]
    public void Adelantar_PeriodoQueNoEsElSiguiente_SeRechaza()
    {
        var calendario = ConActual(conFuturo: true);
        calendario.CrearPeriodo(Codigo("2027-1"), Rango("2027-02-01", "2027-07-31"), new DateOnly(2026, 3, 1), Ahora);

        calendario.ActivarAnticipadamente(Codigo("2027-1"), "motivo", Ahora).Error.Codigo
            .Should().Be("Calendario.NoEsElSiguiente");
    }

    [Fact]
    public void Adelantar_PeriodoActual_SeRechaza()
    {
        var calendario = ConActual();

        calendario.ActivarAnticipadamente(Codigo("2026-1"), "motivo", Ahora).Error.Codigo
            .Should().Be("Calendario.SoloFuturoActivable");
    }
}
