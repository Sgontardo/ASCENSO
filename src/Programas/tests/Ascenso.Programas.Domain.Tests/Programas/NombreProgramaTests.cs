using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Domain.Tests.Programas;

/// <summary>
/// Pruebas unitarias del Value Object <see cref="NombrePrograma"/> (tareas 1.1.3 y 1.1.4).
/// </summary>
public class NombreProgramaTests
{
    [Theory]
    [InlineData("Beca Excelencia")]
    [InlineData("ABC")]          // mínimo 3 caracteres
    [InlineData("  Recortado  ")]
    public void Crear_NombreValido_EsExito(string nombre)
    {
        var resultado = NombrePrograma.Crear(nombre);
        resultado.EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_NombreVacioONulo_EsFallo(string? nombre)
    {
        var resultado = NombrePrograma.Crear(nombre);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("NombrePrograma.Vacio");
    }

    [Theory]
    [InlineData("AB")]   // 2 chars → muy corto
    [InlineData("A")]
    public void Crear_NombreMuyCorto_EsFallo(string nombre)
    {
        var resultado = NombrePrograma.Crear(nombre);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("NombrePrograma.DemasiadoCorto");
    }

    [Fact]
    public void Crear_NombreMuyLargo_EsFallo()
    {
        var nombre = new string('A', 121); // 121 chars → demasiado largo
        var resultado = NombrePrograma.Crear(nombre);
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("NombrePrograma.DemasiadoLargo");
    }

    [Fact]
    public void Crear_EspaciosSobrantes_SeRecortan()
    {
        var resultado = NombrePrograma.Crear("  Beca Test  ");
        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Valor.Should().Be("Beca Test");
    }

    [Fact]
    public void Normalizado_EsMinusculas()
    {
        var nombre = NombrePrograma.Crear("Beca EXCELENCIA").Valor;
        nombre.Normalizado.Should().Be("beca excelencia");
    }

    [Fact]
    public void Crear_NombreExacto120Chars_EsExito()
    {
        var nombre = new string('A', 120);
        NombrePrograma.Crear(nombre).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Crear_NombreExacto3Chars_EsExito()
    {
        NombrePrograma.Crear("ABC").EsExito.Should().BeTrue();
    }
}
