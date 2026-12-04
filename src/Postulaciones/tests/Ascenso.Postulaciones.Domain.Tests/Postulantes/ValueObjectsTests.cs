using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Domain.Tests.Postulantes;

public sealed class ValueObjectsTests
{
    [Theory]
    [InlineData("v", " 12.345.678 ", TipoIdentificacion.V, "12345678")]
    [InlineData("E", "87-654-321", TipoIdentificacion.E, "87654321")]
    [InlineData("p", "ab-123 456", TipoIdentificacion.P, "AB123456")]
    public void Identificacion_normaliza_tipo_y_numero(
        string tipoTexto,
        string numeroTexto,
        TipoIdentificacion tipoEsperado,
        string numeroEsperado)
    {
        var resultado = Identificacion.Crear(tipoTexto, numeroTexto);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.Tipo.Should().Be(tipoEsperado);
        resultado.Valor.NumeroNormalizado.Should().Be(numeroEsperado);
    }

    [Theory]
    [InlineData("X", "12345678")]
    [InlineData("", "12345678")]
    [InlineData("V", "")]
    [InlineData("V", "...---")]
    public void Identificacion_invalida_retorna_error(string tipo, string numero)
    {
        var resultado = Identificacion.Crear(tipo, numero);

        resultado.EsFallido.Should().BeTrue();
    }

    [Fact]
    public void DatosDeContacto_validos_se_crean_correctamente()
    {
        var resultado = DatosDeContacto.Crear("ana@correo.com", "+58 412 1234567", "Av. Principal 123");

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.Correo.Should().Be("ana@correo.com");
    }

    [Theory]
    [InlineData("", "04121234567", "Dir")]
    [InlineData("sin-arroba", "04121234567", "Dir")]
    [InlineData("ana@correo.com", "", "Dir")]
    [InlineData("ana@correo.com", "04121234567", "")]
    public void DatosDeContacto_invalidos_retornan_error(string correo, string telefono, string direccion)
    {
        var resultado = DatosDeContacto.Crear(correo, telefono, direccion);

        resultado.EsFallido.Should().BeTrue();
    }

    [Fact]
    public void DatosSocioeconomicos_ingreso_negativo_retorna_error_FA2()
    {
        var resultado = DatosSocioeconomicos.Crear(-100m, 3);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Perfil.IngresoNegativo");
    }

    [Fact]
    public void DatosSocioeconomicos_composicion_cero_retorna_error_FA2()
    {
        var resultado = DatosSocioeconomicos.Crear(500m, 0);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Perfil.IntegrantesInvalidos");
    }

    [Fact]
    public void DatosSocioeconomicos_cero_ingreso_y_un_integrante_es_valido()
    {
        var resultado = DatosSocioeconomicos.Crear(0m, 1);

        resultado.EsExitoso.Should().BeTrue();
    }
}
