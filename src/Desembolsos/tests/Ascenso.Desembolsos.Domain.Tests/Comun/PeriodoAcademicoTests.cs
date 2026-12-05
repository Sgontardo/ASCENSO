using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class PeriodoAcademicoTests
{
    [Theory]
    [InlineData("2026-1")]
    [InlineData("2026-I")]
    [InlineData("2026-II")]
    [InlineData("2026-III")]
    [InlineData("2026-IV")]
    public void Crear_acepta_ambos_formatos_y_conserva_el_codigo_original(string codigo)
    {
        var r = PeriodoAcademico.Crear(codigo);

        r.EsExito.Should().BeTrue();
        r.Valor.Codigo.Should().Be(codigo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("2026")]
    [InlineData("2026-0")]
    [InlineData("2026-V")]
    [InlineData("26-1")]
    [InlineData("2026-1-2")]
    [InlineData("abcd-1")]
    public void Crear_rechaza_formatos_invalidos(string codigo)
    {
        var r = PeriodoAcademico.Crear(codigo);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Periodo.CodigoInvalido");
    }

    [Fact]
    public void Es_ordenable_por_anio_y_numero()
    {
        var a = PeriodoAcademico.Crear("2025-2").Valor;
        var b = PeriodoAcademico.Crear("2026-1").Valor;
        var c = PeriodoAcademico.Crear("2026-II").Valor;

        (a < b).Should().BeTrue();
        (b < c).Should().BeTrue();
        new[] { c, a, b }.Order().Should().Equal(a, b, c);
    }

    [Fact]
    public void Formato_arabigo_y_romano_del_mismo_periodo_son_equivalentes()
    {
        var arabigo = PeriodoAcademico.Crear("2026-1").Valor;
        var romano = PeriodoAcademico.Crear("2026-I").Valor;

        arabigo.Should().Be(romano);
        arabigo.CompareTo(romano).Should().Be(0);
        arabigo.GetHashCode().Should().Be(romano.GetHashCode());
    }

    [Fact]
    public void Crear_ignora_espacios_alrededor()
    {
        PeriodoAcademico.Crear(" 2026-1 ").Valor.Codigo.Should().Be("2026-1");
    }
}
