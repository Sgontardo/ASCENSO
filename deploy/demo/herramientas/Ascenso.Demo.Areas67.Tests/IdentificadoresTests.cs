using Ascenso.Demo.Areas67;

namespace Ascenso.Demo.Areas67.Tests;

public sealed class IdentificadoresTests
{
    [Fact]
    public void Identificadores_UuidReservado_RespetaPrefijoYFormatoDeterminista()
    {
        // Act
        var primero = Identificadores.Id(123);
        var segundo = Identificadores.Id(123);

        // Assert
        primero.Should().Be(segundo);
        primero.ToString().Should().Be("67de0000-0000-4000-8000-000000000123");
        primero.ToString().Should().StartWith("67de0000-0000-4000-8000-");
    }

    [Fact]
    public void Identificadores_UuidReservado_NoColisionaConPrefijosDeOtrasAreas()
    {
        // Act
        var reservado = Identificadores.Id(1).ToString();
        var areas123 = Guid.Parse("123d0000-0000-4000-8000-000000000001").ToString();
        var areas45 = Guid.Parse("45de0000-0000-4000-8000-000000000001").ToString();

        // Assert
        reservado.Should().NotBe(areas123);
        reservado.Should().NotBe(areas45);
        reservado.Should().NotStartWith("123d0000");
        reservado.Should().NotStartWith("45de0000");
        Guid.TryParse(reservado, out _).Should().BeTrue();
    }

    [Fact]
    public void Identificadores_ProgramaPrincipalConLista_TomaPrimerUuid()
    {
        // Arrange
        const string primero = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";
        const string segundo = "123d0000-0000-4000-8000-000000000999";

        // Act
        var resultado = Identificadores.ProgramaPrincipal($"{primero}, {segundo}", aislado: false);

        // Assert
        resultado.Should().Be(Guid.Parse(primero));
    }

    [Fact]
    public void Identificadores_ProgramaPrincipalAisladoSinConfiguracion_UsaUuidPorDefecto()
    {
        // Act
        var resultado = Identificadores.ProgramaPrincipal((string?)null, aislado: true);

        // Assert
        resultado.ToString().Should().Be("8a2c5d10-3b4e-4f61-8c70-00000000c0a1");
    }
}
