using System.Globalization;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class DineroTests
{
    [Fact]
    public void Crear_con_datos_validos_normaliza_la_moneda_a_mayusculas()
    {
        var r = Dinero.Crear(300m, "usd");

        r.EsExito.Should().BeTrue();
        r.Valor.Monto.Should().Be(300m);
        r.Valor.Moneda.Should().Be("USD");
    }

    [Fact]
    public void Crear_con_monto_negativo_falla()
    {
        var r = Dinero.Crear(-1m, "USD");

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Dinero.MontoNegativo");
    }

    [Fact]
    public void Crear_con_mas_de_dos_decimales_falla()
    {
        var r = Dinero.Crear(10.123m, "USD");

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Dinero.DemasiadosDecimales");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("U5D")]
    public void Crear_con_moneda_invalida_falla(string moneda)
    {
        var r = Dinero.Crear(10m, moneda);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Dinero.MonedaInvalida");
    }

    [Fact]
    public void Cero_es_valido_pero_no_es_positivo()
    {
        var cero = Dinero.Cero("USD");

        cero.Monto.Should().Be(0m);
        cero.EsPositivo.Should().BeFalse();
    }

    [Fact]
    public void Sumar_de_la_misma_moneda_suma_los_montos()
    {
        var a = Dinero.Crear(300m, "USD").Valor;
        var b = Dinero.Crear(150.50m, "USD").Valor;

        (a + b).Monto.Should().Be(450.50m);
    }

    [Fact]
    public void Sumar_monedas_distintas_lanza()
    {
        var a = Dinero.Crear(1m, "USD").Valor;
        var b = Dinero.Crear(1m, "EUR").Valor;

        var accion = () => a + b;

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Restar_devuelve_la_diferencia()
    {
        var a = Dinero.Crear(1200m, "USD").Valor;
        var b = Dinero.Crear(900m, "USD").Valor;

        var r = a.Restar(b);

        r.EsExito.Should().BeTrue();
        r.Valor.Monto.Should().Be(300m);
    }

    [Fact]
    public void Restar_algo_mayor_falla_en_vez_de_dar_negativo()
    {
        var a = Dinero.Crear(100m, "USD").Valor;
        var b = Dinero.Crear(101m, "USD").Valor;

        var r = a.Restar(b);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Dinero.ResultadoNegativo");
    }

    [Fact]
    public void Restar_monedas_distintas_falla()
    {
        var a = Dinero.Crear(100m, "USD").Valor;
        var b = Dinero.Crear(1m, "EUR").Valor;

        a.Restar(b).Error.Codigo.Should().Be("Dinero.MonedaDistinta");
    }

    [Fact]
    public void Comparar_respeta_el_monto_en_la_misma_moneda()
    {
        var menor = Dinero.Crear(1200m, "USD").Valor;
        var igual = Dinero.Crear(1200.00m, "USD").Valor;
        var mayor = Dinero.Crear(1300m, "USD").Valor;

        (mayor > menor).Should().BeTrue();
        (menor <= igual).Should().BeTrue();
        (menor >= mayor).Should().BeFalse();
    }

    [Fact]
    public void Comparar_monedas_distintas_lanza()
    {
        var a = Dinero.Crear(1m, "USD").Valor;
        var b = Dinero.Crear(1m, "EUR").Valor;

        var accion = () => a < b;

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Igualdad_es_por_monto_y_moneda()
    {
        Dinero.Crear(300m, "USD").Valor.Should().Be(Dinero.Crear(300.00m, "usd").Valor);
        Dinero.Crear(300m, "USD").Valor.Should().NotBe(Dinero.Crear(300m, "EUR").Valor);
    }

    [Fact]
    public void ToString_no_depende_de_la_cultura_del_hilo()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-VE");

            Dinero.Crear(1200m, "USD").Valor.ToString().Should().Be("1200.00 USD");
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
