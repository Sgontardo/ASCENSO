using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class BecaActivarTests
{
    [Fact]
    public void Activar_desde_Otorgada_pasa_a_Activa()
    {
        var beca = Otorgada(compromisoExigido: true);

        var r = beca.Activar(Decision("Compromiso aprobado"));

        r.EsExito.Should().BeTrue();
        beca.Estado.Should().Be(EstadoBeca.Activa);
        beca.CompromisoAprobado.Should().BeTrue();
    }

    [Fact]
    public void Al_activar_PeriodosCubiertos_es_uno()
    {
        var beca = Otorgada();
        beca.PeriodosCubiertos.Should().Be(0);

        beca.Activar(Decision());

        beca.PeriodosCubiertos.Should().Be(1);
    }

    [Fact]
    public void Al_activar_VersionDeEstado_crece()
    {
        var beca = Otorgada();
        var antes = beca.VersionDeEstado;

        beca.Activar(Decision());

        beca.VersionDeEstado.Should().Be(antes + 1);
    }

    [Fact]
    public void Registra_BecaActivada_con_el_contrato_completo_y_el_ContextoDeDecision()
    {
        var beca = Otorgada(compromisoExigido: true);
        var decision = Decision("Compromiso aprobado", Ahora.AddDays(3));

        beca.Activar(decision);

        var e = beca.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<BecaActivada>().Subject;
        e.BecaId.Should().Be(beca.Id.Valor);
        e.BecarioId.Should().Be(beca.BecarioId.Valor);
        e.PersonaId.Should().Be(beca.PersonaId.Valor);
        e.ProgramaId.Should().Be(beca.ProgramaId.Valor);
        e.UniversidadId.Should().Be(beca.UniversidadId.Valor);
        e.Periodo.Should().Be(beca.PeriodoActual.Codigo);
        e.PeriodoAcademicoId.Should().Be(beca.PeriodoAcademicoId);
        e.MontoAprobadoDelPeriodo.Should().Be(beca.MontoAprobadoDelPeriodo);
        e.CompromisoExigido.Should().BeTrue();
        e.VersionDeEstado.Should().Be(2);
        e.Decision.Should().Be(decision);
        e.Instante.Should().Be(decision.Instante);
        e.OcurridoEn.Should().Be(decision.Instante);
    }

    [Fact]
    public void Activar_una_beca_ya_Activa_es_exito_sin_cambios_ni_eventos()
    {
        var beca = Otorgada();
        beca.Activar(Decision());
        beca.LimpiarEventos();
        var version = beca.VersionDeEstado;

        var r = beca.Activar(Decision("Entrega repetida"));

        r.EsExito.Should().BeTrue();
        beca.Estado.Should().Be(EstadoBeca.Activa);
        beca.VersionDeEstado.Should().Be(version);
        beca.PeriodosCubiertos.Should().Be(1);
        beca.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Activar_la_beca_ya_activada_sin_compromiso_es_idempotente()
    {
        var beca = Beca.Otorgar(Datos(compromisoExigido: false), Decision()).Valor;
        beca.LimpiarEventos();

        var r = beca.Activar(Decision());

        r.EsExito.Should().BeTrue();
        beca.VersionDeEstado.Should().Be(2);
        beca.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoBeca.Concluida)]
    [InlineData(EstadoBeca.Revocada)]
    public void Estados_finales_son_inmodificables(EstadoBeca final)
    {
        var beca = Reconstituida(final, versionDeEstado: 5);

        var r = beca.Activar(Decision());

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(BecaErrors.EstadoFinal(final));
        beca.Estado.Should().Be(final);
        beca.VersionDeEstado.Should().Be(5);
        beca.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoBeca.Suspendida)]
    [InlineData(EstadoBeca.Renovada)]
    public void Activar_solo_se_permite_desde_Otorgada(EstadoBeca estado)
    {
        var beca = Reconstituida(estado, versionDeEstado: 3);

        var r = beca.Activar(Decision());

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(BecaErrors.TransicionNoPermitida(estado, EstadoBeca.Activa));
        beca.Estado.Should().Be(estado);
        beca.VersionDeEstado.Should().Be(3);
        beca.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Activar_sin_ContextoDeDecision_lanza()
    {
        var beca = Otorgada();
        var activar = () => beca.Activar(null!);

        activar.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Reconstituir_no_registra_eventos()
        => Reconstituida(EstadoBeca.Activa, 2).EventosPendientes.Should().BeEmpty();

    private static Beca Reconstituida(EstadoBeca estado, long versionDeEstado)
        => Beca.Reconstituir(Datos(), estado, versionDeEstado, periodosCubiertos: 1, compromisoAprobado: true);
}
