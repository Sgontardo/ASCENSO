using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Comites.ComiteDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Comites;

public class DesignarJefaturaTests
{
    [Fact]
    public void DesignarAUnMiembroActivo_LoDejaComoJefatura_YRegistraElEvento()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());

        var resultado = comite.DesignarJefatura(ana.UsuarioId, Ahora);

        resultado.EsExito.Should().BeTrue();
        comite.JefaturaId.Should().Be(ana.UsuarioId);
        comite.EsJefatura(ana.UsuarioId).Should().BeTrue();
        var evento = comite.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<JefaturaDelComiteDesignada>().Subject;
        evento.ProgramaId.Should().Be(comite.ProgramaId);
        evento.UsuarioId.Should().Be(ana.UsuarioId);
        evento.JefaturaAnteriorId.Should().BeNull();
    }

    [Fact]
    public void CA_14_3_DesignarAOtroMiembro_SoloElNuevoQuedaComoJefatura()
    {
        var ana = Interno();
        var luis = Externo();
        var comite = Con(ana, luis);
        comite.DesignarJefatura(ana.UsuarioId, Ahora);
        comite.LimpiarEventos();

        var resultado = comite.DesignarJefatura(luis.UsuarioId, Ahora);

        resultado.EsExito.Should().BeTrue();
        comite.JefaturaId.Should().Be(luis.UsuarioId);
        comite.EsJefatura(ana.UsuarioId).Should().BeFalse();
        comite.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<JefaturaDelComiteDesignada>()
            .Which.JefaturaAnteriorId.Should().Be(ana.UsuarioId);
    }

    [Fact]
    public void DesignarAUnMiembroInactivo_Falla_SinCambiarLaJefatura_NiRegistrarEvento()
    {
        var ana = Interno();
        var luis = Externo();
        var comite = Con(ana, luis);
        comite.DesignarJefatura(ana.UsuarioId, Ahora);
        comite.DesactivarMiembro(luis.UsuarioId, Ahora);
        comite.LimpiarEventos();

        var resultado = comite.DesignarJefatura(luis.UsuarioId, Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ComiteErrors.MiembroNoActivo);
        comite.JefaturaId.Should().Be(ana.UsuarioId);
        comite.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void DesignarAQuienNoEsMiembro_Falla_SinRegistrarEvento()
    {
        var comite = Con(Interno(), Externo());

        var resultado = comite.DesignarJefatura(UsuarioId.Nuevo(), Ahora);

        resultado.Error.Should().Be(ComiteErrors.MiembroNoActivo);
        comite.JefaturaId.Should().BeNull();
        comite.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void DesignarDeNuevoALaJefaturaActual_NoGeneraOtroEvento()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());
        comite.DesignarJefatura(ana.UsuarioId, Ahora);
        comite.LimpiarEventos();

        var resultado = comite.DesignarJefatura(ana.UsuarioId, Ahora);

        resultado.EsExito.Should().BeTrue();
        comite.EventosPendientes.Should().BeEmpty();
    }
}
