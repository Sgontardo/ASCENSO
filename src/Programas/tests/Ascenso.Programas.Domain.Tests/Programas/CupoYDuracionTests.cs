using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Domain.Tests.Programas;

/// <summary>
/// Pruebas de <see cref="Cupo"/> (tareas 1.1.5–1.1.6) y <see cref="DuracionEnPeriodos"/> (1.1.7–1.1.8).
/// </summary>
public class CupoYDuracionTests
{
    // ── Cupo ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Cupo_Crear_CeroONegativo_EsFallo(int valor)
    {
        var resultado = Cupo.Crear(valor);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Cupo.DebeSerPositivo");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(1_000)]
    public void Cupo_Crear_Positivo_EsExito(int valor)
    {
        var resultado = Cupo.Crear(valor);
        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Valor.Should().Be(valor);
    }

    // ── DuracionEnPeriodos ────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5)]
    public void DuracionEnPeriodos_Crear_CeroONegativo_EsFallo(int valor)
    {
        var resultado = DuracionEnPeriodos.Crear(valor);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("DuracionEnPeriodos.DebeSerPositivo");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(12)]
    public void DuracionEnPeriodos_Crear_Positivo_EsExito(int valor)
    {
        var resultado = DuracionEnPeriodos.Crear(valor);
        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Valor.Should().Be(valor);
    }
}
