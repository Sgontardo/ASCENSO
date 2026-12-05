using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.DatosDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class EstrategiaMensualTests
{
    private readonly EstrategiaMensual _estrategia = new();

    [Fact]
    public void Expone_su_modalidad()
    {
        _estrategia.Modalidad.Should().Be(ModalidadDePago.Mensual);
    }

    [Fact]
    public void CA_42_1_Mensual_propone_4_desembolsos_de_300_al_becario()
    {
        var r = _estrategia.Proponer(Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos());

        r.EsExito.Should().BeTrue();
        r.Valor.Select(p => p.Monto.Monto).Should().Equal(300m, 300m, 300m, 300m);
        r.Valor.Select(p => p.Fecha).Should().Equal(
            new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 1), new DateOnly(2026, 5, 1), new DateOnly(2026, 6, 1));
        r.Valor.Should().OnlyContain(p => p.Destinatario == Destinatario.ParaBecario(Becario));
    }

    [Fact]
    public void Cuotas_que_no_dividen_exacto_suman_exactamente_y_la_ultima_absorbe()
    {
        var periodo = Periodo(new DateOnly(2026, 3, 1), new DateOnly(2026, 5, 31));

        var r = _estrategia.Proponer(Aprobado(1000m), periodo, Destinos());

        r.Valor.Select(p => p.Monto.Monto).Should().Equal(333.33m, 333.33m, 333.34m);
        r.Valor.Sum(p => p.Monto.Monto).Should().Be(1000m);
    }

    [Fact]
    public void Periodo_que_inicia_el_31_ajusta_al_ultimo_dia_de_cada_mes_sin_salir_del_periodo()
    {
        var periodo = Periodo(new DateOnly(2026, 1, 31), new DateOnly(2026, 4, 30));

        var r = _estrategia.Proponer(Aprobado(1200m), periodo, Destinos());

        r.Valor.Select(p => p.Fecha).Should().Equal(
            new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31), new DateOnly(2026, 4, 30));
        r.Valor.Should().OnlyContain(p => periodo.Contiene(p.Fecha));
    }

    [Fact]
    public void Periodo_menor_a_un_mes_propone_una_sola_cuota_al_inicio()
    {
        var periodo = Periodo(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 20));

        var r = _estrategia.Proponer(Aprobado(1200m), periodo, Destinos());

        r.Valor.Should().ContainSingle();
        r.Valor.Single().Monto.Monto.Should().Be(1200m);
        r.Valor.Single().Fecha.Should().Be(new DateOnly(2026, 3, 1));
    }

    [Fact]
    public void Criterio_del_extremo_si_el_fin_cae_justo_N_meses_despues_del_inicio_esa_fecha_cuenta()
    {
        var periodo = Periodo(new DateOnly(2026, 3, 1), new DateOnly(2026, 7, 1));

        var r = _estrategia.Proponer(Aprobado(1000m), periodo, Destinos());

        r.Valor.Should().HaveCount(5);
    }

    [Fact]
    public void Monto_demasiado_pequeno_para_las_cuotas_falla()
    {
        var periodo = Periodo(new DateOnly(2026, 3, 1), new DateOnly(2026, 5, 31));

        var r = _estrategia.Proponer(Aprobado(0.02m), periodo, Destinos());

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Dinero.MontoInsuficienteParaRepartir");
    }
}

public class EstrategiaPorSemestreTests
{
    private readonly EstrategiaPorSemestre _estrategia = new();

    [Fact]
    public void Expone_su_modalidad()
    {
        _estrategia.Modalidad.Should().Be(ModalidadDePago.PorSemestre);
    }

    [Fact]
    public void Propone_un_solo_desembolso_por_el_total_al_inicio_para_el_becario()
    {
        var r = _estrategia.Proponer(Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos());

        r.EsExito.Should().BeTrue();
        var unico = r.Valor.Should().ContainSingle().Subject;
        unico.Monto.Monto.Should().Be(1200m);
        unico.Fecha.Should().Be(new DateOnly(2026, 3, 1));
        unico.Destinatario.Should().Be(Destinatario.ParaBecario(Becario));
    }
}

public class EstrategiaPagoDirectoALaUniversidadTests
{
    private readonly EstrategiaPagoDirectoALaUniversidad _estrategia = new();

    [Fact]
    public void Expone_su_modalidad()
    {
        _estrategia.Modalidad.Should().Be(ModalidadDePago.PagoDirectoALaUniversidad);
    }

    [Fact]
    public void CA_42_2_El_destinatario_es_la_universidad_aliada()
    {
        var r = _estrategia.Proponer(Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos());

        r.EsExito.Should().BeTrue();
        var unico = r.Valor.Should().ContainSingle().Subject;
        unico.Monto.Monto.Should().Be(1200m);
        unico.Fecha.Should().Be(new DateOnly(2026, 3, 1));
        unico.Destinatario.Should().Be(Destinatario.ParaUniversidad(Universidad));
    }

    [Fact]
    public void Sin_universidad_aliada_falla()
    {
        var r = _estrategia.Proponer(Aprobado(1200m), PeriodoDeCuatroMeses(), Destinos(conUniversidad: false));

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Planificacion.SinUniversidadAliada");
    }
}
