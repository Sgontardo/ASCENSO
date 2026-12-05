using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.CalendarioDePrueba;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.DatosDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class CalendarioDeDesembolsosAgregarTests
{
    private static readonly DateOnly Mayo = new(2026, 5, 15);

    private static Result Agregar(
        CalendarioDeDesembolsos calendario,
        decimal monto,
        DateOnly? fecha = null,
        CondicionesParaProgramar? condiciones = null,
        Destinatario? destinatario = null,
        PeriodoDelCalendario? periodo = null) =>
        calendario.AgregarDesembolso(
            condiciones ?? Condiciones(),
            periodo ?? PeriodoDeCuatroMeses(),
            Dinero.Crear(monto, "USD").Valor,
            fecha ?? Mayo,
            destinatario ?? Destinatario.ParaBecario(Becario),
            Ahora);

    // ── Tope (INV-CAL-01) ────────────────────────────────────────────────────

    [Fact]
    public void CA_42_6_Con_900_programados_agregar_400_se_rechaza_e_informa_el_maximo_300()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado), (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Programado));

        var r = Agregar(c, 400m);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Calendario.TopeExcedido");
        r.Error.Mensaje.Should().Contain("300.00");
        c.Desembolsos.Should().HaveCount(3);
        c.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Con_900_programados_agregar_300_queda_Programado_en_el_mismo_calendario()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado), (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Programado));

        var r = Agregar(c, 300m);

        r.EsExito.Should().BeTrue();
        c.Desembolsos.Should().HaveCount(4);
        var nuevo = c.Desembolsos.Last();
        nuevo.Estado.Should().Be(EstadoDesembolso.Programado);
        nuevo.Monto.Monto.Should().Be(300m);
        nuevo.FechaProgramada.Should().Be(Mayo);
        nuevo.Destinatario.Should().Be(Destinatario.ParaBecario(Becario));
        nuevo.DesembolsoOrigenId.Should().BeNull();
    }

    [Fact]
    public void Un_Detenido_cuenta_en_el_tope()
    {
        var c = Rehidratado((900m, EstadoDesembolso.Detenido));

        Agregar(c, 400m).Error.Codigo.Should().Be("Calendario.TopeExcedido");
        Agregar(c, 300m).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Un_Pagado_cuenta_en_el_tope()
    {
        var c = Rehidratado((900m, EstadoDesembolso.Pagado));

        Agregar(c, 400m).Error.Codigo.Should().Be("Calendario.TopeExcedido");
        Agregar(c, 300m).EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(EstadoDesembolso.Fallido)]
    [InlineData(EstadoDesembolso.Devuelto)]
    [InlineData(EstadoDesembolso.Cancelado)]
    public void Fallido_Devuelto_y_Cancelado_no_cuentan_en_el_tope(EstadoDesembolso estado)
    {
        var c = Rehidratado((1200m, estado));

        Agregar(c, 1200m).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Llegar_exactamente_al_tope_es_valido()
    {
        var c = Rehidratado((900m, EstadoDesembolso.Programado));

        Agregar(c, 300m).EsExito.Should().BeTrue();
    }

    // ── Eventos ──────────────────────────────────────────────────────────────

    [Fact]
    public void Publica_solo_DesembolsoProgramado_del_desembolso_nuevo()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));

        Agregar(c, 300m);

        var evento = c.EventosPendientes.Should().ContainSingle().Subject.Should().BeOfType<DesembolsoProgramado>().Subject;
        evento.DesembolsoId.Should().Be(c.Desembolsos.Last().Id);
        evento.BecaId.Should().Be(Beca);
        evento.BecarioId.Should().Be(Becario);
        evento.Monto.Should().Be(300m);
        evento.Fecha.Should().Be(Mayo);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    // ── INV-CAL-02 ───────────────────────────────────────────────────────────

    [Fact]
    public void Monto_cero_se_rechaza()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));

        var r = c.AgregarDesembolso(Condiciones(), PeriodoDeCuatroMeses(), Dinero.Cero("USD"), Mayo,
            Destinatario.ParaBecario(Becario), Ahora);

        r.Error.Codigo.Should().Be("Calendario.MontoNoPositivo");
    }

    [Fact]
    public void Fecha_fuera_del_periodo_se_rechaza()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));

        var r = Agregar(c, 300m, new DateOnly(2026, 7, 1));

        r.Error.Codigo.Should().Be("Calendario.FechaFueraDelPeriodo");
        c.Desembolsos.Should().HaveCount(1);
    }

    [Fact]
    public void Moneda_distinta_se_rechaza()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));

        var r = c.AgregarDesembolso(Condiciones(), PeriodoDeCuatroMeses(), Dinero.Crear(100m, "EUR").Valor, Mayo,
            Destinatario.ParaBecario(Becario), Ahora);

        r.Error.Codigo.Should().Be("Calendario.MonedaDistinta");
    }

    // ── INV-CAL-03 y coherencia ──────────────────────────────────────────────

    [Fact]
    public void Beca_no_activa_se_rechaza()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));

        Agregar(c, 300m, condiciones: Condiciones(EstadoDeBecaParaCalendario.Suspendida))
            .Error.Codigo.Should().Be("Calendario.BecaNoActiva");
    }

    [Fact]
    public void Compromiso_exigido_y_no_aprobado_se_rechaza()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));

        Agregar(c, 300m, condiciones: Condiciones(compromisoExigido: true))
            .Error.Codigo.Should().Be("Calendario.CompromisoNoAprobado");
    }

    [Fact]
    public void Pago_al_becario_sin_datos_de_pago_se_rechaza_pero_a_la_universidad_no()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));
        var sinDatos = Condiciones(datosDePago: false);

        Agregar(c, 300m, condiciones: sinDatos).Error.Codigo.Should().Be("Calendario.SinDatosDePago");
        Agregar(c, 300m, condiciones: sinDatos, destinatario: Destinatario.ParaUniversidad(Universidad))
            .EsExito.Should().BeTrue();
    }

    [Fact]
    public void Condiciones_de_otra_beca_se_rechazan()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));
        var ajena = new CondicionesParaProgramar(
            BecaId.Nuevo(), Becario, EstadoDeBecaParaCalendario.Activa, false, false, true);

        Agregar(c, 300m, condiciones: ajena).Error.Codigo.Should().Be("Calendario.BecaInconsistente");
    }

    [Fact]
    public void Periodo_de_otro_codigo_se_rechaza()
    {
        var c = Rehidratado((300m, EstadoDesembolso.Programado));
        var otro = PeriodoDelCalendario.Crear(
            PeriodoAcademico.Crear("2026-2").Valor, new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 31)).Valor;

        Agregar(c, 300m, new DateOnly(2026, 9, 1), periodo: otro)
            .Error.Codigo.Should().Be("Calendario.PeriodoInconsistente");
    }
}
