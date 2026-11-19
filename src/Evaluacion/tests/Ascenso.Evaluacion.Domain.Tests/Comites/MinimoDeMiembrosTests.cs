using static Ascenso.Evaluacion.Domain.Tests.Comites.ComiteDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Comites;

public class MinimoDeMiembrosTests
{
    [Fact]
    public void CA_14_2_UnSoloMiembroActivo_NoCumpleElMinimo()
    {
        Con(Interno()).CumpleMinimoDeMiembros.Should().BeFalse();
    }

    [Fact]
    public void DosMiembrosActivos_CumplenElMinimo()
    {
        Con(Interno(), Externo()).CumpleMinimoDeMiembros.Should().BeTrue();
    }

    [Fact]
    public void DosMiembros_ConUnoInactivo_NoCumplenElMinimo()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());

        comite.DesactivarMiembro(ana.UsuarioId, Ahora);

        comite.CumpleMinimoDeMiembros.Should().BeFalse();
    }

    [Fact]
    public void ComiteSinMiembros_NoCumpleElMinimo()
    {
        Con().CumpleMinimoDeMiembros.Should().BeFalse();
    }
}
