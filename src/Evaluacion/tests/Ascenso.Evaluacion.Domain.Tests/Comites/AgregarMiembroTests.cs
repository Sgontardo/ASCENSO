using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Comites.ComiteDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Comites;

public class AgregarMiembroTests
{
    [Fact]
    public void CA_14_1_ProgramaSinComite_AgregaInternoYExterno_QuedanDosActivosConSusEventos()
    {
        var programaId = ProgramaId.Nuevo();
        var comite = ComiteEvaluador.Conformar(programaId);
        var interno = Interno();
        var externo = Externo();

        var r1 = comite.AgregarMiembro(interno, Ahora);
        var r2 = comite.AgregarMiembro(externo, Ahora);

        r1.EsExito.Should().BeTrue();
        r2.EsExito.Should().BeTrue();
        comite.ProgramaId.Should().Be(programaId);
        comite.Miembros.Should().HaveCount(2).And.OnlyContain(m => m.EstaActivo);
        comite.Miembros.Should().ContainSingle(m => m.UsuarioId == interno.UsuarioId && m.Tipo == TipoDeMiembro.Interno);
        comite.Miembros.Should().ContainSingle(m => m.UsuarioId == externo.UsuarioId && m.Tipo == TipoDeMiembro.Externo);

        var eventos = comite.EventosPendientes.OfType<MiembroAgregadoAlComite>().ToList();
        eventos.Should().HaveCount(2);
        eventos.Select(e => e.UsuarioId).Should().BeEquivalentTo(new[] { interno.UsuarioId, externo.UsuarioId });
        eventos.Should().OnlyContain(e => e.ProgramaId == programaId && e.OcurridoEn == Ahora);
    }

    [Fact]
    public void ComiteRecienConformado_NoTieneMiembrosNiJefatura()
    {
        var comite = ComiteEvaluador.Conformar(ProgramaId.Nuevo());

        comite.Miembros.Should().BeEmpty();
        comite.JefaturaId.Should().BeNull();
        comite.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void MiembroYaActivo_NoSeDuplica_NiGeneraEvento()
    {
        var ana = Interno();
        var comite = Con(ana);

        var resultado = comite.AgregarMiembro(ana, Ahora);

        resultado.EsExito.Should().BeTrue();
        comite.Miembros.Should().ContainSingle();
        comite.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_37_MiembroInactivo_AgregadoDeNuevo_SeReactivaSinDuplicarse()
    {
        var ana = Interno();
        var comite = Con(ana, Externo());
        comite.DesactivarMiembro(ana.UsuarioId, Ahora);
        comite.LimpiarEventos();

        var resultado = comite.AgregarMiembro(ana, Ahora.AddDays(1));

        resultado.EsExito.Should().BeTrue();
        comite.Miembros.Where(m => m.UsuarioId == ana.UsuarioId).Should().ContainSingle()
            .Which.EstaActivo.Should().BeTrue();
        comite.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<MiembroAgregadoAlComite>()
            .Which.EsReincorporacion.Should().BeTrue();
    }

    [Fact]
    public void RD_37_Reincorporacion_ConservaLaFechaDeIncorporacionOriginal()
    {
        var ana = Interno();
        var comite = Con(ana);
        comite.DesactivarMiembro(ana.UsuarioId, Ahora.AddDays(1));

        comite.AgregarMiembro(ana, Ahora.AddDays(2));

        var miembro = comite.Miembros.Single();
        miembro.IncorporadoEn.Should().Be(Ahora);
        miembro.DesactivadoEn.Should().BeNull();
    }

    [Fact]
    public void FA_5_UnaMismaPersona_PuedeIntegrarComitesDeDistintosProgramas()
    {
        var ana = Interno();
        var comiteA = ComiteEvaluador.Conformar(ProgramaId.Nuevo());
        var comiteB = ComiteEvaluador.Conformar(ProgramaId.Nuevo());

        comiteA.AgregarMiembro(ana, Ahora).EsExito.Should().BeTrue();
        comiteB.AgregarMiembro(ana, Ahora).EsExito.Should().BeTrue();

        comiteA.EsMiembroActivo(ana.UsuarioId).Should().BeTrue();
        comiteB.EsMiembroActivo(ana.UsuarioId).Should().BeTrue();
    }
}
