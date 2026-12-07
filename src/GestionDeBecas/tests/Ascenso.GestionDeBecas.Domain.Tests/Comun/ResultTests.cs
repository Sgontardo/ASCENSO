using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.Comun;

public class ResultTests
{
    private static readonly Error ErrorDePrueba = new("Prueba.Error", "Algo salió mal.");

    [Fact]
    public void Exito_no_tiene_error()
    {
        var r = Result.Exito();

        r.EsExito.Should().BeTrue();
        r.EsFallo.Should().BeFalse();
        r.Error.Should().Be(Error.Ninguno);
    }

    [Fact]
    public void Fallo_lleva_el_error()
    {
        var r = Result.Fallo(ErrorDePrueba);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(ErrorDePrueba);
    }

    [Fact]
    public void Fallo_sin_error_lanza()
    {
        var crear = () => Result.Fallo(Error.Ninguno);
        crear.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Result_generico_exitoso_expone_el_valor()
    {
        Result<int> r = 42;

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be(42);
    }

    [Fact]
    public void Result_generico_fallido_no_expone_valor()
    {
        Result<int> r = ErrorDePrueba;

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(ErrorDePrueba);
        var leer = () => r.Valor;
        leer.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Error_se_convierte_implicitamente_en_fallo()
    {
        Result r = ErrorDePrueba;
        r.EsFallo.Should().BeTrue();
    }

    [Fact]
    public void Errores_comunes_tienen_codigos_estables()
    {
        Error.Validacion("x").Codigo.Should().Be("Validacion.Datos");
        Error.NoEncontrado("x").Codigo.Should().Be("General.NoEncontrado");
        Error.Conflicto("x").Codigo.Should().Be("Concurrencia.Conflicto");
        Error.AccesoDenegado.Codigo.Should().Be("General.AccesoDenegado");
    }
}
