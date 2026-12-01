using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Domain.Tests.Programas;

/// <summary>
/// Pruebas unitarias del Value Object <see cref="Dinero"/> (tareas 1.1.1 y 1.1.2).
/// </summary>
public class DineroTests
{
    // ── Crear ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(0.01)]
    [InlineData(999.99)]
    [InlineData(1_000_000)]
    public void Crear_ValorValido_EsExito(decimal valor)
    {
        var resultado = Dinero.Crear(valor);
        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Valor.Should().Be(valor);
    }

    [Theory]
    [InlineData(1.001)]
    [InlineData(0.123)]
    [InlineData(-0.001)]
    public void Crear_MasDeDosDecimales_EsFallo(decimal valor)
    {
        var resultado = Dinero.Crear(valor);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Dinero.DecimalesExcesivos");
    }

    // ── CrearPositivo ─────────────────────────────────────────────────────────

    [Fact]
    public void CrearPositivo_CeroOMenor_EsFallo()
    {
        Dinero.CrearPositivo(0m).EsFallo.Should().BeTrue();
        Dinero.CrearPositivo(-1m).EsFallo.Should().BeTrue();
    }

    [Fact]
    public void CrearPositivo_ValorPositivo_EsExito()
    {
        var r = Dinero.CrearPositivo(0.01m);
        r.EsExito.Should().BeTrue();
    }

    // ── Sumar ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Sumar_DosMontos_DevuelveTotal()
    {
        // CA-26.1: 30.000 + 20.000 = 50.000
        var a = Dinero.Crear(30_000m).Valor;
        var b = Dinero.Crear(20_000m).Valor;

        var total = Dinero.Sumar([a, b]);

        total.Valor.Should().Be(50_000m);
    }

    [Fact]
    public void Sumar_ListaVacia_DevuelveCero()
    {
        var total = Dinero.Sumar([]);
        total.Valor.Should().Be(0m);
    }

    // ── Multiplicar ───────────────────────────────────────────────────────────

    [Fact]
    public void Multiplicar_50PorCiento_Sobre1200_Devuelve600()
    {
        // CA-34.1 / tarea 1.2.4
        var base_ = Dinero.Crear(1_200m).Valor;
        var resultado = base_.Multiplicar(50m / 100m);
        resultado.Valor.Should().Be(600m);
    }

    [Fact]
    public void Multiplicar_ResultadoRedondea2Decimales()
    {
        var base_ = Dinero.Crear(100m).Valor;
        var resultado = base_.Multiplicar(1m / 3m); // 33.333...
        resultado.Valor.Should().Be(33.33m);
    }
}
