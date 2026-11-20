using Ascenso.Evaluacion.Domain.Ciclos;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>Límites de los Value Objects de la rúbrica (HU-15 paso 6, FA-2, RD-43; 11-value-objects).</summary>
public class ValueObjectsDeLaRubricaTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("100.01")]
    [InlineData("33.333")]
    public void Peso_FueraDeRangoOConMasDeDosDecimales_SeRechaza(string valor)
    {
        var resultado = Peso.Crear(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPesoInvalido);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("33.33")]
    [InlineData("100")]
    public void Peso_MayorQueCeroHastaCienConDosDecimales_SeAcepta(string valor)
    {
        var numero = decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);

        var resultado = Peso.Crear(numero);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Valor.Should().Be(numero);
    }

    [Theory]
    [InlineData(10, 5)]   // CA-15.3: máximo menor que el mínimo
    [InlineData(5, 5)]    // máximo igual al mínimo
    [InlineData(-1, 10)]  // valores negativos
    [InlineData(-5, -1)]
    public void Rango_InvalidoONegativo_SeRechaza(int minimo, int maximo)
    {
        var resultado = RangoDePuntuacion.Crear(minimo, maximo);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoRangoInvalido);
    }

    [Fact]
    public void Rango_ConMasDeDosDecimales_SeRechaza() =>
        RangoDePuntuacion.Crear(0m, 10.005m).EsFallo.Should().BeTrue();

    [Fact]
    public void Rango_CeroADiez_SeAcepta()
    {
        var resultado = RangoDePuntuacion.Crear(0m, 10m);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Minimo.Should().Be(0m);
        resultado.Valor.Maximo.Should().Be(10m);
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("101")]
    [InlineData("20.125")]
    public void Umbral_FueraDeCeroACienOConMasDeDosDecimales_SeRechaza(string valor)
    {
        var resultado = UmbralDeDiscrepancia.Crear(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoUmbralInvalido);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(100)]
    public void Umbral_EntreCeroYCienIncluidos_SeAcepta(int valor) =>
        UmbralDeDiscrepancia.Crear(valor).Valor.Puntos.Should().Be(valor);

    [Theory]
    [InlineData("-5")]
    [InlineData("100.5")]
    [InlineData("60.001")]
    public void PuntajeMinimo_FueraDeCeroACienOConMasDeDosDecimales_SeRechaza(string valor)
    {
        var resultado = PuntajeMinimoDeAprobacion.Crear(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPuntajeMinimoInvalido);
    }

    [Fact]
    public void PuntajeMinimo_Sesenta_SeAcepta() =>
        PuntajeMinimoDeAprobacion.Crear(60m).Valor.Valor.Should().Be(60m);

    [Fact]
    public void ValueObjects_ConLosMismosValores_SonIguales()
    {
        Peso.Crear(40m).Valor.Should().Be(Peso.Crear(40.00m).Valor);
        RangoDePuntuacion.Crear(0m, 10m).Valor.Should().Be(RangoDePuntuacion.Crear(0m, 10m).Valor);
    }
}
