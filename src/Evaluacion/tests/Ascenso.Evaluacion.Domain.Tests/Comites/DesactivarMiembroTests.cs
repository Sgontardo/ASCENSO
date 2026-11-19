using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Comites.ComiteDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Comites;

public class DesactivarMiembroTests
{
    [Fact]
    public void DesactivarAUnMiembroActivo_LoDejaInactivo_ConservandoloEnElComite()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());
        var despues = Ahora.AddDays(3);

        var resultado = comite.DesactivarMiembro(ana.UsuarioId, despues);

        resultado.EsExito.Should().BeTrue();
        var miembro = comite.Miembros.Single(m => m.UsuarioId == ana.UsuarioId);
        miembro.EstaActivo.Should().BeFalse();
        miembro.DesactivadoEn.Should().Be(despues);
        comite.Miembros.Should().HaveCount(2);
    }

    [Fact]
    public void DesactivarAUnMiembro_RegistraMiembroDesactivadoDelComite()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());

        comite.DesactivarMiembro(ana.UsuarioId, Ahora);

        var evento = comite.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<MiembroDesactivadoDelComite>().Subject;
        evento.ProgramaId.Should().Be(comite.ProgramaId);
        evento.UsuarioId.Should().Be(ana.UsuarioId);
        evento.EraJefatura.Should().BeFalse();
    }

    [Fact]
    public void RD_38_DesactivarALaJefatura_DejaElComiteSinJefatura()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());
        comite.DesignarJefatura(ana.UsuarioId, Ahora);
        comite.LimpiarEventos();

        comite.DesactivarMiembro(ana.UsuarioId, Ahora);

        comite.JefaturaId.Should().BeNull();
        comite.EsMiembroActivo(ana.UsuarioId).Should().BeFalse();
        comite.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<MiembroDesactivadoDelComite>()
            .Which.EraJefatura.Should().BeTrue();
    }

    [Fact]
    public void DesactivarAUnMiembroYaInactivo_NoGeneraEvento()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());
        comite.DesactivarMiembro(ana.UsuarioId, Ahora);
        comite.LimpiarEventos();

        var resultado = comite.DesactivarMiembro(ana.UsuarioId, Ahora);

        resultado.EsExito.Should().BeTrue();
        comite.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void DesactivarAQuienNoEsMiembro_Falla_ConMiembroNoEncontrado()
    {
        var comite = Con(Interno());

        var resultado = comite.DesactivarMiembro(UsuarioId.Nuevo(), Ahora);

        resultado.Error.Should().Be(ComiteErrors.MiembroNoEncontrado);
        comite.EventosPendientes.Should().BeEmpty();
    }
}
