using Ascenso.Administracion.Domain.Calendario;
using static Ascenso.Administracion.Domain.Tests.Calendario.CalendarioDePrueba;

namespace Ascenso.Administracion.Domain.Tests.Calendario;

public class PeriodoSiguienteFaltanteTests
{
    [Fact]
    public void FA_6_TreintaDiasAntesDelFinSinFuturo_AvisaALaDireccion()
    {
        var calendario = ConActual(); // 2026-1 termina el 31/07

        calendario.VerificarPeriodoSiguiente(new DateOnly(2026, 7, 1), Ahora).Should().BeTrue();

        calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<PeriodoSiguienteFaltante>()
            .Which.Actual.Should().Be("2026-1");
    }

    [Fact]
    public void MasDeTreintaDiasAntes_NoAvisa()
    {
        ConActual().VerificarPeriodoSiguiente(new DateOnly(2026, 6, 30), Ahora).Should().BeFalse();
    }

    [Fact]
    public void ConPeriodoFuturo_NoAvisa()
    {
        ConActual(conFuturo: true).VerificarPeriodoSiguiente(new DateOnly(2026, 7, 20), Ahora).Should().BeFalse();
    }

    [Fact]
    public void AvisoDePeriodoFaltante_VariasRevisiones_SeEnviaUnaSolaVezPorPeriodo()
    {
        var calendario = ConActual();
        calendario.VerificarPeriodoSiguiente(new DateOnly(2026, 7, 1), Ahora);
        calendario.LimpiarEventos();

        calendario.VerificarPeriodoSiguiente(new DateOnly(2026, 7, 2), Ahora).Should().BeFalse();
        calendario.EventosPendientes.Should().BeEmpty();
    }
}
