using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class ConclusionTests
{
    [Theory]
    [InlineData(EstadoBeca.Suspendida)]
    [InlineData(EstadoBeca.Revocada)]
    [InlineData(EstadoBeca.Concluida)]
    [InlineData(EstadoBeca.Otorgada)]
    public void Solo_activas_o_renovadas(EstadoBeca estado)
    {
        var b = Beca.Reconstituir(Datos(duracion: 4), estado, 7, 4, true, versionFinanciera: 6);
        Assert.True(b.Concluir(CausaDeConclusion.DuracionCumplida, Decision()).EsFallo);
        Assert.Empty(b.EventosPendientes);
    }

    [Fact]
    public void Renovada_cubre_cuarto_periodo_con_base_financiera_distinta()
    {
        var b = Beca.Reconstituir(Datos(duracion: 4), EstadoBeca.Renovada, 7, 4, true, versionFinanciera: 6);
        Assert.True(b.Concluir(CausaDeConclusion.DuracionCumplida, Decision()).EsExito);
        var e = Assert.IsType<Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos.BecaConcluida>(Assert.Single(b.EventosPendientes));
        Assert.Equal(6, e.VersionFinancieraAnterior);
        Assert.Equal(8, e.VersionDeEstado);
    }

    [Fact]
    public void Rechazo_posterior_habilita_conclusion()
    {
        var b = Otorgada();
        b.Activar(Decision());
        var v = new VentanaDeRenovacion(b.ProgramaId, Guid.NewGuid(), Ascenso.GestionDeBecas.Domain.Comun.PeriodoAcademico.Crear("2027-1").Valor, Ahora.AddDays(-1), Ahora.AddDays(1));
        var r = b.SolicitarRenovacion(Guid.NewGuid(), v, b.MontoAprobadoDelPeriodo, Decision()).Valor;
        Assert.Null(b.CausaPosible(Ahora));
        b.RegistrarResultadoDeReserva(r.Id, Guid.NewGuid(), Decision());
        Assert.True(b.RechazarRenovacion(r, "Promedio", Decision()).EsExito);
        Assert.True(b.Concluir(CausaDeConclusion.RenovacionRechazada, Decision()).EsExito);
    }

    [Fact]
    public void Autorizacion_solo_para_su_periodo_y_pendiente_impide_concluir()
    {
        var b = Otorgada();
        b.Activar(Decision());
        var id = Guid.NewGuid();
        Assert.True(b.MarcarSinSolicitud(id, Decision()).EsExito);
        Assert.True(b.MarcarSinSolicitud(id, Decision()).EsFallo);
        Assert.True(b.AutorizarSolicitudTardia(Ahora.AddDays(1), Decision()).EsExito);
        Assert.Null(b.CausaPosible(Ahora));
        Assert.Equal(CausaDeConclusion.SinSolicitudDeRenovacion, b.CausaPosible(Ahora.AddDays(2)));
        var v = new VentanaDeRenovacion(b.ProgramaId, id, Ascenso.GestionDeBecas.Domain.Comun.PeriodoAcademico.Crear("2027-1").Valor, Ahora.AddDays(-5), Ahora.AddDays(-1));
        Assert.True(b.SolicitarRenovacion(Guid.NewGuid(), v, null, Decision()).EsExito);
        Assert.Null(b.CausaPosible(Ahora.AddDays(2)));
    }

    [Fact]
    public void Ultimo_periodo_solo_concluye_una_vez()
    {
        var b = Beca.Otorgar(Datos(duracion: 1), Decision()).Valor;
        b.Activar(Decision());
        Assert.True(b.MarcarSinSolicitud(Guid.NewGuid(), Decision()).EsFallo);
        Assert.True(b.Concluir(CausaDeConclusion.DuracionCumplida, Decision()).EsExito);
        Assert.Equal(EstadoBeca.Concluida, b.Estado);
        Assert.True(b.Concluir(CausaDeConclusion.DuracionCumplida, Decision()).EsFallo);
    }
}
