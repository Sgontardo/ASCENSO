using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using Ascenso.GestionDeBecas.Domain.Comun;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class BecaOtorgarTests
{
    [Fact]
    public void Nace_Otorgada_con_el_BecaId_recibido_y_todos_sus_datos()
    {
        var becaId = Guid.NewGuid();
        var datos = Datos(compromisoExigido: true, becaId: becaId);

        var beca = Beca.Otorgar(datos, Decision()).Valor;

        beca.Id.Valor.Should().Be(becaId);
        beca.Estado.Should().Be(EstadoBeca.Otorgada);
        beca.OfertaId.Should().Be(datos.OfertaId);
        beca.BecarioId.Should().Be(datos.BecarioId);
        beca.PersonaId.Should().Be(datos.PersonaId);
        beca.ProgramaId.Should().Be(datos.ProgramaId);
        beca.UniversidadId.Should().Be(datos.UniversidadId);
        beca.PeriodoActual.Should().Be(datos.Periodo);
        beca.PeriodoAcademicoId.Should().Be(datos.PeriodoAcademicoId);
        beca.MontoAprobadoDelPeriodo.Should().Be(datos.MontoAprobadoDelPeriodo);
        beca.DuracionEnPeriodos.Should().Be(datos.DuracionEnPeriodos);
        beca.CompromisoExigido.Should().BeTrue();
        beca.CompromisoAprobado.Should().BeFalse();
        beca.PeriodosCubiertos.Should().Be(0);
        beca.VersionDeEstado.Should().Be(1);
    }

    [Fact]
    public void Registra_BecaOtorgada_con_el_contrato_completo_y_el_ContextoDeDecision()
    {
        var datos = Datos(compromisoExigido: true);
        var decision = Decision();

        var beca = Beca.Otorgar(datos, decision).Valor;

        var e = beca.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<BecaOtorgada>().Subject;
        e.BecaId.Should().Be(datos.BecaId.Valor);
        e.OfertaId.Should().Be(datos.OfertaId.Valor);
        e.BecarioId.Should().Be(datos.BecarioId.Valor);
        e.PersonaId.Should().Be(datos.PersonaId.Valor);
        e.ProgramaId.Should().Be(datos.ProgramaId.Valor);
        e.UniversidadId.Should().Be(datos.UniversidadId.Valor);
        e.Periodo.Should().Be("2026-1");
        e.PeriodoAcademicoId.Should().Be(datos.PeriodoAcademicoId);
        e.MontoAprobadoDelPeriodo.Should().Be(datos.MontoAprobadoDelPeriodo);
        e.DuracionEnPeriodos.Should().Be(datos.DuracionEnPeriodos);
        e.CompromisoExigido.Should().BeTrue();
        e.VersionDeEstado.Should().Be(1);
        e.Decision.Should().Be(decision);
        e.Instante.Should().Be(decision.Instante);
        e.OcurridoEn.Should().Be(decision.Instante);
    }

    [Fact]
    public void Sin_compromiso_exigido_se_activa_en_la_misma_operacion()
    {
        var datos = Datos(compromisoExigido: false);

        var beca = Beca.Otorgar(datos, Decision()).Valor;

        beca.Estado.Should().Be(EstadoBeca.Activa);
        beca.PeriodosCubiertos.Should().Be(1);
        beca.VersionDeEstado.Should().Be(2);
        beca.CompromisoAprobado.Should().BeFalse("no se exigió compromiso");

        beca.EventosPendientes.Select(e => e.GetType())
            .Should().Equal(typeof(BecaOtorgada), typeof(BecaActivada));
        beca.EventosPendientes.OfType<BecaOtorgada>().Single().VersionDeEstado.Should().Be(1);
        beca.EventosPendientes.OfType<BecaActivada>().Single().VersionDeEstado.Should().Be(2);
    }

    [Fact]
    public void Datos_nulos_lanzan()
    {
        var sinDatos = () => Beca.Otorgar(null!, Decision());
        var sinDecision = () => Beca.Otorgar(Datos(), null!);

        sinDatos.Should().Throw<ArgumentNullException>();
        sinDecision.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Identificador_por_defecto_vacio_falla()
    {
        Beca.Otorgar(Datos() with { BecaId = default }, Decision()).Error
            .Should().Be(BecaErrors.IdentificadorRequerido);
        Beca.Otorgar(Datos() with { UniversidadId = default }, Decision()).Error
            .Should().Be(BecaErrors.IdentificadorRequerido);
    }

    [Fact]
    public void Sin_periodo_falla()
        => Beca.Otorgar(Datos() with { Periodo = null! }, Decision()).Error
            .Should().Be(BecaErrors.PeriodoRequerido);

    [Fact]
    public void Sin_PeriodoAcademicoId_falla()
        => Beca.Otorgar(Datos(periodoAcademicoId: Guid.Empty), Decision()).Error
            .Should().Be(BecaErrors.PeriodoAcademicoIdRequerido);

    [Fact]
    public void Monto_cero_falla()
        => Beca.Otorgar(Datos(monto: 0m), Decision()).Error
            .Should().Be(BecaErrors.MontoDebeSerPositivo);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Duracion_no_positiva_falla(int duracion)
        => Beca.Otorgar(Datos(duracion: duracion), Decision()).Error
            .Should().Be(BecaErrors.DuracionInvalida);

    [Fact]
    public void Si_falla_no_registra_eventos()
        => Beca.Otorgar(Datos(monto: 0m), Decision()).EsFallo.Should().BeTrue();
}
