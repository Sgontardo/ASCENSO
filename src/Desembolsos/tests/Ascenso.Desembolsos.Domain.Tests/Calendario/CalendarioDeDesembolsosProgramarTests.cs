using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.CalendarioDePrueba;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.DatosDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class CalendarioDeDesembolsosProgramarTests
{
    private static Result<CalendarioDeDesembolsos> Programar(
        IReadOnlyList<DesembolsoPropuesto>? propuestas = null,
        CondicionesParaProgramar? condiciones = null,
        decimal aprobado = 1200m,
        ModalidadDePago modalidad = ModalidadDePago.Mensual) =>
        CalendarioDeDesembolsos.Programar(
            condiciones ?? Condiciones(), Aprobado(aprobado), PeriodoDeCuatroMeses(),
            modalidad, propuestas ?? CuatroDe300(), Ahora);

    // ── Camino feliz ─────────────────────────────────────────────────────────

    [Fact]
    public void Calendario_valido_nace_con_todos_los_desembolsos_Programados()
    {
        var r = Programar();

        r.EsExito.Should().BeTrue();
        var c = r.Valor;
        c.BecaId.Should().Be(Beca);
        c.BecarioId.Should().Be(Becario);
        c.Periodo.Should().Be(PeriodoAcademico.Crear("2026-1").Valor);
        c.Modalidad.Should().Be(ModalidadDePago.Mensual);
        c.MontoAprobadoDelPeriodo.Monto.Should().Be(1200m);
        c.Desembolsos.Should().HaveCount(4);
        c.Desembolsos.Should().OnlyContain(d => d.Estado == EstadoDesembolso.Programado);
        c.Desembolsos.Should().OnlyContain(d => d.DesembolsoOrigenId == null);
        c.Desembolsos.Select(d => d.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Publica_CalendarioDeDesembolsosProgramado_con_los_datos_minimos()
    {
        var c = Programar().Valor;

        var evento = c.EventosPendientes.OfType<CalendarioDeDesembolsosProgramado>().Should().ContainSingle().Subject;
        evento.BecaId.Should().Be(Beca);
        evento.BecarioId.Should().Be(Becario);
        evento.Periodo.Should().Be("2026-1");
        evento.Modalidad.Should().Be("Mensual");
        evento.MontoTotal.Should().Be(1200m);
        evento.Moneda.Should().Be("USD");
        evento.CantidadDeDesembolsos.Should().Be(4);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void Publica_un_DesembolsoProgramado_por_cada_desembolso()
    {
        var c = Programar().Valor;

        var eventos = c.EventosPendientes.OfType<DesembolsoProgramado>().ToList();
        eventos.Should().HaveCount(4);
        eventos.Select(e => e.DesembolsoId).Should().BeEquivalentTo(c.Desembolsos.Select(d => d.Id));

        var primero = eventos[0];
        primero.Monto.Should().Be(300m);
        primero.Moneda.Should().Be("USD");
        primero.Fecha.Should().Be(new DateOnly(2026, 3, 1));
        primero.DestinatarioTipo.Should().Be("Becario");
        primero.DestinatarioId.Should().Be(Becario.Valor);
    }

    [Fact]
    public void Programar_no_publica_nada_que_mueva_presupuesto_ni_otros_eventos()
    {
        var c = Programar().Valor;

        c.EventosPendientes.Should().OnlyContain(
            e => e is CalendarioDeDesembolsosProgramado || e is DesembolsoProgramado);
        c.EventosPendientes.Should().OnlyContain(e => e is IEventoDeBecario);
    }

    [Fact]
    public void Una_suma_exactamente_igual_al_aprobado_es_valida()
    {
        Programar(new[] { Propuesta(1200m, new DateOnly(2026, 3, 1)) }).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Una_suma_menor_al_aprobado_es_valida()
    {
        Programar(new[] { Propuesta(300m, new DateOnly(2026, 3, 1)) }).EsExito.Should().BeTrue();
    }

    // ── INV-CAL-01: tope ─────────────────────────────────────────────────────

    [Fact]
    public void CA_42_3_Un_calendario_que_suma_1300_con_aprobado_1200_se_rechaza_e_informa_el_maximo()
    {
        var propuestas = new[]
        {
            Propuesta(650m, new DateOnly(2026, 3, 1)),
            Propuesta(650m, new DateOnly(2026, 4, 1))
        };

        var r = Programar(propuestas);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Calendario.TopeExcedido");
        r.Error.Mensaje.Should().Contain("1200.00");
    }

    // ── INV-CAL-02: monto y fecha ────────────────────────────────────────────

    [Fact]
    public void Monto_cero_se_rechaza()
    {
        var propuestas = new[]
        {
            new DesembolsoPropuesto(Dinero.Cero("USD"), new DateOnly(2026, 3, 1), Destinatario.ParaBecario(Becario))
        };

        var r = Programar(propuestas);

        r.Error.Codigo.Should().Be("Calendario.MontoNoPositivo");
    }

    [Theory]
    [InlineData(2026, 2, 28)]
    [InlineData(2026, 7, 1)]
    public void FA_5_Fecha_fuera_del_periodo_se_rechaza_y_senala_la_fecha(int anio, int mes, int dia)
    {
        var fecha = new DateOnly(anio, mes, dia);

        var r = Programar(new[] { Propuesta(300m, fecha) });

        r.Error.Codigo.Should().Be("Calendario.FechaFueraDelPeriodo");
        r.Error.Mensaje.Should().Contain(fecha.ToString("yyyy-MM-dd"));
    }

    [Theory]
    [InlineData(2026, 3, 1)]
    [InlineData(2026, 6, 30)]
    public void Las_fechas_en_los_extremos_del_periodo_son_validas(int anio, int mes, int dia)
    {
        Programar(new[] { Propuesta(300m, new DateOnly(anio, mes, dia)) }).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Un_desembolso_en_otra_moneda_se_rechaza()
    {
        var euros = new DesembolsoPropuesto(
            Dinero.Crear(300m, "EUR").Valor, new DateOnly(2026, 3, 1), Destinatario.ParaBecario(Becario));

        Programar(new[] { euros }).Error.Codigo.Should().Be("Calendario.MonedaDistinta");
    }

    [Fact]
    public void Sin_desembolsos_se_rechaza()
    {
        Programar(Array.Empty<DesembolsoPropuesto>()).Error.Codigo.Should().Be("Calendario.SinDesembolsos");
    }

    [Fact]
    public void El_monto_aprobado_de_otro_periodo_se_rechaza()
    {
        var otroPeriodo = MontoAprobado.Crear(
            Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-2").Valor).Valor;

        var r = CalendarioDeDesembolsos.Programar(
            Condiciones(), otroPeriodo, PeriodoDeCuatroMeses(), ModalidadDePago.Mensual, CuatroDe300(), Ahora);

        r.Error.Codigo.Should().Be("Calendario.PeriodoInconsistente");
    }

    // ── INV-CAL-03: condiciones ──────────────────────────────────────────────

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Otorgada)]
    [InlineData(EstadoDeBecaParaCalendario.Suspendida)]
    [InlineData(EstadoDeBecaParaCalendario.Concluida)]
    [InlineData(EstadoDeBecaParaCalendario.Revocada)]
    public void CA_42_5_Solo_se_programan_becas_Activas_o_Renovadas(EstadoDeBecaParaCalendario estado)
    {
        var r = Programar(condiciones: Condiciones(estado));

        r.Error.Codigo.Should().Be("Calendario.BecaNoActiva");
        r.Error.Mensaje.Should().Contain(estado.ToString());
    }

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Activa)]
    [InlineData(EstadoDeBecaParaCalendario.Renovada)]
    public void Becas_Activas_o_Renovadas_pueden_programarse(EstadoDeBecaParaCalendario estado)
    {
        Programar(condiciones: Condiciones(estado)).EsExito.Should().BeTrue();
    }

    [Fact]
    public void CA_42_4_Compromiso_exigido_y_no_aprobado_se_rechaza()
    {
        var r = Programar(condiciones: Condiciones(compromisoExigido: true, compromisoAprobado: false));

        r.Error.Codigo.Should().Be("Calendario.CompromisoNoAprobado");
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void Compromiso_aprobado_o_no_exigido_permite_programar(bool exigido, bool aprobado)
    {
        Programar(condiciones: Condiciones(compromisoExigido: exigido, compromisoAprobado: aprobado))
            .EsExito.Should().BeTrue();
    }

    [Fact]
    public void FA_3_Pago_al_becario_sin_datos_de_pago_se_rechaza()
    {
        var r = Programar(condiciones: Condiciones(datosDePago: false));

        r.Error.Codigo.Should().Be("Calendario.SinDatosDePago");
    }

    [Fact]
    public void Pago_directo_a_la_universidad_no_exige_datos_de_pago_del_becario()
    {
        var propuestas = new[] { Propuesta(1200m, new DateOnly(2026, 3, 1), aLaUniversidad: true) };

        var r = Programar(propuestas, Condiciones(datosDePago: false), modalidad: ModalidadDePago.PagoDirectoALaUniversidad);

        r.EsExito.Should().BeTrue();
        r.Valor.Desembolsos.Single().Destinatario.Should().Be(Destinatario.ParaUniversidad(Universidad));
    }

    [Fact]
    public void Si_hay_incumplimiento_de_condiciones_y_de_tope_prevalece_la_condicion()
    {
        var r = Programar(
            new[] { Propuesta(5000m, new DateOnly(2026, 3, 1)) },
            Condiciones(EstadoDeBecaParaCalendario.Suspendida));

        r.Error.Codigo.Should().Be("Calendario.BecaNoActiva");
    }
}
