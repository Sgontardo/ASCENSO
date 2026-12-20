using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

namespace Ascenso.GestionDeBecas.ArchitectureTests;

public class ReglasDeRenovacionTests
{
    [Fact]
    public void La_reserva_remota_no_se_envuelve_en_una_transaccion_del_pipeline()
    {
        typeof(IComandoTransaccional).IsAssignableFrom(typeof(SolicitarRenovacion)).Should().BeFalse();
        typeof(IComandoTransaccional).IsAssignableFrom(typeof(AprobarRenovacion)).Should().BeFalse();
        typeof(IComandoTransaccional).IsAssignableFrom(typeof(Ascenso.GestionDeBecas.Application.CicloDeVida.SuspenderBeca)).Should().BeFalse();
        typeof(Renovacion).GetConstructors().Should().BeEmpty();
        typeof(Renovacion).GetMethod("ConfirmarReserva").Should().BeNull();
    }
}
