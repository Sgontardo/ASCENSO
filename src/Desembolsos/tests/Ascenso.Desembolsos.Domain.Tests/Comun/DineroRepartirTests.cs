using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class DineroRepartirTests
{
    private static Dinero Usd(decimal monto) => Dinero.Crear(monto, "USD").Valor;

    [Fact]
    public void Reparte_en_partes_iguales_cuando_divide_exacto()
    {
        var r = Usd(1200m).Repartir(4);

        r.EsExito.Should().BeTrue();
        r.Valor.Select(d => d.Monto).Should().Equal(300m, 300m, 300m, 300m);
    }

    [Fact]
    public void La_ultima_cuota_absorbe_el_redondeo()
    {
        var r = Usd(1000m).Repartir(3);

        r.Valor.Select(d => d.Monto).Should().Equal(333.33m, 333.33m, 333.34m);
    }

    [Theory]
    [InlineData(1000, 3)]
    [InlineData(100, 7)]
    [InlineData(1200, 5)]
    [InlineData(0.10, 3)]
    public void La_suma_de_las_cuotas_es_exactamente_el_monto(double monto, int partes)
    {
        var total = Usd((decimal)monto);

        var cuotas = total.Repartir(partes).Valor;

        cuotas.Should().HaveCount(partes);
        cuotas.Sum(c => c.Monto).Should().Be(total.Monto);
        cuotas.Should().OnlyContain(c => c.Monto > 0m);
        cuotas.Should().OnlyContain(c => c.Moneda == "USD");
    }

    [Fact]
    public void Una_sola_parte_devuelve_el_monto_completo()
    {
        Usd(1200m).Repartir(1).Valor.Single().Monto.Should().Be(1200m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Cero_o_menos_partes_falla(int partes)
    {
        Usd(100m).Repartir(partes).Error.Codigo.Should().Be("Dinero.PartesInvalidas");
    }

    [Fact]
    public void Monto_demasiado_pequeno_para_las_partes_falla()
    {
        Usd(0.02m).Repartir(3).Error.Codigo.Should().Be("Dinero.MontoInsuficienteParaRepartir");
    }
}
