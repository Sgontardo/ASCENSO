using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.Comun;

/// <summary>Mismo contrato que Ascenso.Desembolsos.Domain.Comun.PeriodoAcademico (Shared Kernel, decisión 10).</summary>
public class PeriodoAcademicoTests
{
    [Theory]
    [InlineData("2026-1", 2026, 1)]
    [InlineData("2026-2", 2026, 2)]
    [InlineData("2026-I", 2026, 1)]
    [InlineData("2026-IV", 2026, 4)]
    [InlineData(" 2027-3 ", 2027, 3)]
    public void Crear_acepta_ambos_formatos(string codigo, int anio, int numero)
    {
        var p = PeriodoAcademico.Crear(codigo).Valor;

        p.Anio.Should().Be(anio);
        p.Numero.Should().Be(numero);
        p.Codigo.Should().Be(codigo.Trim());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026")]
    [InlineData("26-1")]
    [InlineData("2026-0")]
    [InlineData("2026-V")]
    [InlineData("2026/1")]
    public void Crear_rechaza_codigos_invalidos(string? codigo)
        => PeriodoAcademico.Crear(codigo).Error.Should().Be(PeriodoErrors.CodigoInvalido);

    [Fact]
    public void Ambos_formatos_del_mismo_periodo_son_iguales()
    {
        var arabigo = PeriodoAcademico.Crear("2026-1").Valor;
        var romano = PeriodoAcademico.Crear("2026-I").Valor;

        (arabigo == romano).Should().BeTrue();
        arabigo.GetHashCode().Should().Be(romano.GetHashCode());
        arabigo.ToString().Should().Be("2026-1");
    }

    [Fact]
    public void Ordena_por_anio_y_numero()
    {
        var a = PeriodoAcademico.Crear("2026-2").Valor;
        var b = PeriodoAcademico.Crear("2027-1").Valor;

        (a < b).Should().BeTrue();
        (b >= a).Should().BeTrue();
    }
}
