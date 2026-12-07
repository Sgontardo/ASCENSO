using Ascenso.Administracion.Domain.Calendario;
using static Ascenso.Administracion.Domain.Tests.Calendario.CalendarioDePrueba;

namespace Ascenso.Administracion.Domain.Tests.Calendario;

public class EditarYEliminarPeriodoTests
{
    [Fact]
    public void FA_3_ExtenderElFinDelActualSinSolaparseConElSiguiente_SeGuarda()
    {
        var calendario = ConActual(conFuturo: true);

        var resultado = calendario.EditarFechas(Codigo("2026-1"), Rango("2026-02-01", "2026-08-10"), Ahora);

        resultado.EsExito.Should().BeTrue();
        calendario.Periodo("2026-1").Rango.Fin.Should().Be(new DateOnly(2026, 8, 10));
        calendario.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<PeriodoAcademicoModificado>();
    }

    [Fact]
    public void ExtenderElActualHastaSolaparseConElSiguiente_SeRechaza()
    {
        var calendario = ConActual(conFuturo: true);

        calendario.EditarFechas(Codigo("2026-1"), Rango("2026-02-01", "2026-08-20"), Ahora).Error.Codigo
            .Should().Be("Calendario.Solapamiento");
    }

    [Fact]
    public void DelActual_NoSePuedeCambiarLaFechaDeInicio()
    {
        var calendario = ConActual();

        calendario.EditarFechas(Codigo("2026-1"), Rango("2026-01-15", "2026-07-31"), Ahora).Error.Codigo
            .Should().Be("Calendario.InicioDelActualNoEditable");
    }

    [Fact]
    public void UnFuturo_PuedeCambiarAmbasFechas()
    {
        var calendario = ConActual(conFuturo: true);

        calendario.EditarFechas(Codigo("2026-2"), Rango("2026-09-01", "2026-12-20"), Ahora).EsExito.Should().BeTrue();

        calendario.Periodo("2026-2").Rango.Should().Be(Rango("2026-09-01", "2026-12-20"));
    }

    [Fact]
    public void UnAnterior_NoSeEdita()
    {
        var calendario = ConActual(conFuturo: true);
        calendario.ActivarPeriodosQueInician(new DateOnly(2026, 8, 15), Ahora);

        calendario.EditarFechas(Codigo("2026-1"), Rango("2026-02-01", "2026-08-01"), Ahora).Error.Codigo
            .Should().Be("Calendario.AnteriorNoEditable");
    }

    [Fact]
    public void EditarUnPeriodoQueNoExiste_DevuelveNoEncontrado()
    {
        ConActual().EditarFechas(Codigo("2030-1"), Rango("2030-02-01", "2030-07-31"), Ahora).Error.Codigo
            .Should().Be("Calendario.PeriodoNoEncontrado");
    }

    [Fact]
    public void FuturoSinUso_SeElimina()
    {
        var calendario = ConActual(conFuturo: true);

        calendario.EliminarPeriodo(Codigo("2026-2"), estaLigado: false, Ahora).EsExito.Should().BeTrue();

        calendario.Buscar(Codigo("2026-2")).Should().BeNull();
        calendario.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<PeriodoAcademicoEliminado>();
    }

    [Fact]
    public void CA_78_6_FuturoConAlgoLigado_NoSeElimina()
    {
        var calendario = ConActual(conFuturo: true);

        calendario.EliminarPeriodo(Codigo("2026-2"), estaLigado: true, Ahora).Error.Codigo
            .Should().Be("Calendario.PeriodoEnUso");
        calendario.Buscar(Codigo("2026-2")).Should().NotBeNull();
    }

    [Fact]
    public void ElActual_NoSeElimina()
    {
        ConActual().EliminarPeriodo(Codigo("2026-1"), estaLigado: false, Ahora).Error.Codigo
            .Should().Be("Calendario.SoloFuturoEliminable");
    }
}
