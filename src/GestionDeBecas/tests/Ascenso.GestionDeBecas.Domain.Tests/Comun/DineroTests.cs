using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.Comun;

/// <summary>Mismo contrato que Ascenso.Desembolsos.Domain.Comun.Dinero (Shared Kernel, decisión 10).</summary>
public class DineroTests
{
    private static Dinero Usd(decimal monto) => Dinero.Crear(monto, "USD").Valor;

    [Fact]
    public void Crear_normaliza_la_moneda_a_mayusculas()
    {
        var r = Dinero.Crear(1500.50m, " usd ");

        r.EsExito.Should().BeTrue();
        r.Valor.Monto.Should().Be(1500.50m);
        r.Valor.Moneda.Should().Be("USD");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("US")]
    [InlineData("USDT")]
    [InlineData("U5D")]
    public void Crear_con_moneda_invalida_falla(string? moneda)
        => Dinero.Crear(10m, moneda).Error.Should().Be(DineroErrors.MonedaInvalida);

    [Fact]
    public void Crear_negativo_falla()
        => Dinero.Crear(-0.01m, "USD").Error.Should().Be(DineroErrors.MontoNegativo);

    [Fact]
    public void Crear_con_mas_de_dos_decimales_falla()
        => Dinero.Crear(10.001m, "USD").Error.Should().Be(DineroErrors.DemasiadosDecimales);

    [Fact]
    public void Cero_es_no_positivo()
    {
        Dinero.Cero("USD").Monto.Should().Be(0m);
        Dinero.Cero("USD").EsPositivo.Should().BeFalse();
        Usd(0.01m).EsPositivo.Should().BeTrue();
    }

    [Fact]
    public void Sumar_misma_moneda()
        => (Usd(10.25m) + Usd(4.75m)).Should().Be(Usd(15m));

    [Fact]
    public void Sumar_monedas_distintas_lanza()
    {
        var sumar = () => Usd(1m) + Dinero.Crear(1m, "EUR").Valor;
        sumar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Restar_devuelve_result()
    {
        Usd(10m).Restar(Usd(4m)).Valor.Should().Be(Usd(6m));
        Usd(4m).Restar(Usd(10m)).Error.Should().Be(DineroErrors.ResultadoNegativo);
        Usd(4m).Restar(Dinero.Crear(1m, "EUR").Valor).Error.Should().Be(DineroErrors.MonedaDistinta);
    }

    [Fact]
    public void Repartir_la_ultima_cuota_absorbe_el_resto()
    {
        var cuotas = Usd(100m).Repartir(3).Valor;

        cuotas.Select(c => c.Monto).Should().Equal(33.33m, 33.33m, 33.34m);
    }

    [Fact]
    public void Repartir_en_cero_partes_falla()
        => Usd(100m).Repartir(0).Error.Should().Be(DineroErrors.PartesInvalidas);

    [Fact]
    public void Comparar_misma_moneda()
    {
        (Usd(2m) > Usd(1m)).Should().BeTrue();
        (Usd(1m) <= Usd(1m)).Should().BeTrue();
    }

    [Fact]
    public void ToString_usa_dos_decimales_y_moneda()
        => Usd(1500m).ToString().Should().Be("1500.00 USD");
}
