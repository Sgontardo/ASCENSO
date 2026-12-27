using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class ResultTests
{
    private static readonly Error ErrorDePrueba = new("Prueba.Error", "Error de prueba.");

    [Fact]
    public void Result_CuandoEsExito_NoTieneError()
    {
        var resultado = Result.Exito();

        resultado.EsExito.Should().BeTrue();
        resultado.EsFallo.Should().BeFalse();
        resultado.Error.Should().Be(Error.Ninguno);
    }

    [Fact]
    public void Result_CuandoEsFallo_ConservaElError()
    {
        var resultado = Result.Fallo(ErrorDePrueba);

        resultado.EsExito.Should().BeFalse();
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
        resultado.EsFallo.Should().BeFalse();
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
    public void Error_Fabricas_TienenCodigosYMensajesEsperados()
    {
        Error.Ninguno.Codigo.Should().BeEmpty();
        Error.Ninguno.Mensaje.Should().BeEmpty();

        Error.AccesoDenegado.Codigo.Should().Be("General.AccesoDenegado");
        Error.AccesoDenegado.Mensaje.Should().NotBeNullOrWhiteSpace();

        var validacion = Error.Validacion("dato inválido");
        validacion.Codigo.Should().Be("Validacion.Datos");
        validacion.Mensaje.Should().Be("dato inválido");

        var noEncontrado = Error.NoEncontrado("no existe el registro");
        noEncontrado.Codigo.Should().EndWith(".NoEncontrado");
        noEncontrado.Mensaje.Should().Be("no existe el registro");

        var conflicto = Error.Conflicto("ya existe un registro");
        conflicto.Codigo.Should().Be("Concurrencia.Conflicto");
        conflicto.Mensaje.Should().Be("ya existe un registro");
    }
}
