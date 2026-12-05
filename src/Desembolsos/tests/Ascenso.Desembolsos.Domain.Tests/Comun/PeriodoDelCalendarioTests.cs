using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class PeriodoDelCalendarioTests
{
    private static readonly PeriodoAcademico Codigo = PeriodoAcademico.Crear("2026-1").Valor;

    [Fact]
    public void Crear_valido_expone_codigo_y_fechas()
    {
        var r = PeriodoDelCalendario.Crear(Codigo, new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30));

        r.EsExito.Should().BeTrue();
        r.Valor.Codigo.Should().Be(Codigo);
        r.Valor.FechaInicio.Should().Be(new DateOnly(2026, 3, 1));
        r.Valor.FechaFin.Should().Be(new DateOnly(2026, 6, 30));
    }

    [Fact]
    public void Crear_con_fin_anterior_al_inicio_falla()
    {
        var r = PeriodoDelCalendario.Crear(Codigo, new DateOnly(2026, 6, 30), new DateOnly(2026, 3, 1));

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Periodo.FechasInvalidas");
    }

    [Fact]
    public void Un_periodo_de_un_solo_dia_es_valido()
    {
        var dia = new DateOnly(2026, 3, 1);

        PeriodoDelCalendario.Crear(Codigo, dia, dia).EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(2026, 3, 1, true)]
    [InlineData(2026, 6, 30, true)]
    [InlineData(2026, 5, 15, true)]
    [InlineData(2026, 2, 28, false)]
    [InlineData(2026, 7, 1, false)]
    public void Contiene_incluye_los_extremos(int anio, int mes, int dia, bool esperado)
    {
        var periodo = PeriodoDelCalendario.Crear(Codigo, new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30)).Valor;

        periodo.Contiene(new DateOnly(anio, mes, dia)).Should().Be(esperado);
    }
}
