using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Tests.Comun;

public class ResultTests
{
    private static readonly Error ErrorDePrueba = new("Prueba.Error", "Error de prueba.");

    [Fact]
    public void Exito_NoTieneError()
    {
        var resultado = Result.Exito();

        resultado.EsExito.Should().BeTrue();
        resultado.EsFallo.Should().BeFalse();
        resultado.Error.Should().Be(Error.Ninguno);
    }

    [Fact]
    public void Fallo_ConservaElError()
    {
        var resultado = Result.Fallo(ErrorDePrueba);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ErrorDePrueba);
    }

    [Fact]
    public void Fallo_ConErrorNinguno_LanzaExcepcion()
    {
        var accion = () => Result.Fallo(Error.Ninguno);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ResultadoTipado_Exitoso_ExponeElValor()
    {
        Result<int> resultado = 42;

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(42);
    }

    [Fact]
    public void ResultadoTipado_Fallido_NoExponeValor()
    {
        Result<int> resultado = ErrorDePrueba;

        resultado.EsFallo.Should().BeTrue();
        var leerValor = () => resultado.Valor;
        leerValor.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ConversionImplicita_DesdeError_CreaUnFallo()
    {
        Result resultado = ErrorDePrueba;

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ErrorDePrueba);
    }

    [Fact]
    public void ErroresGenerales_TienenCodigosEstables()
    {
        Error.AccesoDenegado.Codigo.Should().Be("General.AccesoDenegado");
        Error.ConflictoDeConcurrencia.Codigo.Should().Be("Concurrencia.Conflicto");
        Error.Validacion("dato inválido").Codigo.Should().StartWith("Validacion.");
    }
}
