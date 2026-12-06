using Ascenso.Administracion.Domain.Calendario;
using static Ascenso.Administracion.Domain.Tests.Calendario.CalendarioDePrueba;

namespace Ascenso.Administracion.Domain.Tests.Calendario;

public class CrearPeriodoTests
{
    [Fact]
    public void CA_78_1_NuevoPeriodoSinSolapamiento_QuedaFuturoYSeRegistraElEvento()
    {
        var calendario = ConActual();

        var resultado = calendario.CrearPeriodo(
            Codigo("2026-2"), Rango("2026-08-15", "2026-12-15"), new DateOnly(2026, 7, 20), Ahora);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Estado.Should().Be(EstadoDePeriodo.Futuro);
        calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<PeriodoAcademicoCreado>()
            .Which.Codigo.Should().Be("2026-2");
    }

    [Fact]
    public void CA_78_2_FechasQueSeSolapan_SeRechazanYNoSeGuarda()
    {
        var calendario = ConActual();

        var resultado = calendario.CrearPeriodo(
            Codigo("2026-2"), Rango("2026-07-15", "2026-12-15"), new DateOnly(2026, 7, 1), Ahora);

        resultado.Error.Codigo.Should().Be("Calendario.Solapamiento");
        calendario.Periodos.Should().ContainSingle();
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_1_CodigoRepetido_SeRechaza()
    {
        var calendario = ConActual(conFuturo: true);

        var resultado = calendario.CrearPeriodo(
            Codigo("2026-2"), Rango("2027-02-01", "2027-07-31"), new DateOnly(2026, 7, 1), Ahora);

        resultado.Error.Codigo.Should().Be("Calendario.CodigoRepetido");
    }

    [Fact]
    public void D_A7_05_PrimerPeriodoQueYaEmpezo_QuedaActualDirectamente()
    {
        var calendario = CalendarioAcademico.Nuevo();

        var resultado = calendario.CrearPeriodo(
            Codigo("2026-2"), Rango("2026-08-15", "2026-12-15"), new DateOnly(2026, 9, 1), Ahora);

        resultado.Valor.Estado.Should().Be(EstadoDePeriodo.Actual);
        calendario.Actual.Should().BeSameAs(resultado.Valor);
        calendario.EventosPendientes.Should().HaveCount(2)
            .And.ContainSingle(e => e is PeriodoActualCambiado);
    }

    [Fact]
    public void PrimerPeriodoQueTodaviaNoEmpieza_QuedaFuturo()
    {
        var calendario = CalendarioAcademico.Nuevo();

        var resultado = calendario.CrearPeriodo(
            Codigo("2026-2"), Rango("2026-08-15", "2026-12-15"), new DateOnly(2026, 7, 1), Ahora);

        resultado.Valor.Estado.Should().Be(EstadoDePeriodo.Futuro);
        calendario.Actual.Should().BeNull();
    }

    [Fact]
    public void PeriodoQueYaTermino_SeRegistraComoAnteriorYNoCreaUnSegundoActual()
    {
        var calendario = ConActual();

        var resultado = calendario.CrearPeriodo(
            Codigo("2025-2"), Rango("2025-09-01", "2026-01-31"), new DateOnly(2026, 3, 1), Ahora);

        resultado.Valor.Estado.Should().Be(EstadoDePeriodo.Anterior);
        calendario.Periodos.Count(p => p.Estado == EstadoDePeriodo.Actual).Should().Be(1);
        calendario.ActivarPeriodosQueInician(new DateOnly(2026, 3, 2), Ahora).Should().BeFalse();
    }
}
