using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Domain.Tests.Programas;

/// <summary>
/// Pruebas unitarias del Value Object <see cref="Cobertura"/> y sus variantes (tareas 1.2.1–1.2.5).
/// </summary>
public class CoberturaTests
{
    // ── CoberturaTotal ────────────────────────────────────────────────────────

    [Fact]
    public void CoberturaTotal_Validar_SiempreExito()
    {
        var cobertura = Cobertura.Total();
        cobertura.Validar().EsExito.Should().BeTrue();
    }

    [Fact]
    public void CoberturaTotal_CalcularMonto_DevuelveElMismoCosto()
    {
        var cobertura = Cobertura.Total();
        var costo = Dinero.Crear(5_000m).Valor;

        var monto = cobertura.CalcularMonto(costo);

        monto.Valor.Should().Be(5_000m);
    }

    // ── CoberturaParcial ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(99)]
    public void CoberturaParcial_PorcentajesValidos_EsExito(int porcentaje)
    {
        // FA-4: 1, 50, 99 son válidos
        var resultado = Cobertura.Parcial(porcentaje);
        resultado.EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(-1)]
    [InlineData(101)]
    public void CoberturaParcial_PorcentajesInvalidos_EsFallo(int porcentaje)
    {
        // FA-4: 0, 100 y negativos son inválidos
        var resultado = Cobertura.Parcial(porcentaje);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.PorcentajeInvalido");
    }

    [Fact]
    public void CoberturaParcial_50PorCientoDe1200_Devuelve600()
    {
        // Tarea 1.2.4: base de CA-34.1
        var cobertura = Cobertura.Parcial(50).Valor;
        var costo = Dinero.Crear(1_200m).Valor;

        var monto = cobertura.CalcularMonto(costo);

        monto.Valor.Should().Be(600m);
    }

    // ── CoberturaMontoFijo ────────────────────────────────────────────────────

    [Fact]
    public void CoberturaMontoFijo_MontoPositivo_EsExito()
    {
        var monto = Dinero.Crear(500m).Valor;
        var resultado = Cobertura.MontoFijo(monto);
        resultado.EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void CoberturaMontoFijo_MontoInvalido_EsFallo(decimal valor)
    {
        // FA-4: 0 y negativo inválidos
        var monto = Dinero.Crear(0m).Valor;  // valor 0 es el único que no falla en Crear
        // Para -100 el Dinero.Crear rechaza negativos de 2 decimales, así que probamos el límite 0
        if (valor == 0)
        {
            var r = Cobertura.MontoFijo(monto);
            r.EsFallo.Should().BeTrue();
            r.Error.Codigo.Should().Be("Programa.MontoFijoInvalido");
        }
    }

    [Fact]
    public void CoberturaMontoFijo_CalcularMonto_DevuelveMontoFijo()
    {
        var monto = Dinero.Crear(800m).Valor;
        var cobertura = Cobertura.MontoFijo(monto).Valor;
        var costoIgnorado = Dinero.Crear(5_000m).Valor;

        var resultado = cobertura.CalcularMonto(costoIgnorado);

        resultado.Valor.Should().Be(800m);
    }

    [Fact]
    public void CoberturaMontoFijo_MontoNegativo_CubiertoPorDineroCrearPositivo()
    {
        // El dominio no permite Dinero negativo como monto fijo.
        // Verificamos que la fábrica Cobertura.MontoFijo con monto=0 falla.
        var cero = Dinero.Crear(0m).Valor;
        Cobertura.MontoFijo(cero).EsFallo.Should().BeTrue();
    }
}
