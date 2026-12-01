using Ascenso.Desembolsos.Application.DatosDePago;

namespace Ascenso.Desembolsos.Application.Tests.DatosDePago;

public class RegistrarDatosDePagoValidatorTests
{
    private readonly RegistrarDatosDePagoValidator _validador = new();

    private static RegistrarDatosDePago Valido() =>
        new(Guid.NewGuid(), "Banco Uno", "Ahorro", "01020000001234567891",
            new TitularDto("Ana Pérez", "V-12345678"), false);

    [Fact]
    public void Comando_completo_es_valido() =>
        _validador.Validate(Valido()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("", "Ahorro", "0102", "banco")]
    [InlineData("Banco Uno", "", "0102", "tipo de cuenta")]
    [InlineData("Banco Uno", "Ahorro", "", "número de cuenta")]
    public void FA_1_Campos_vacios_senalan_el_campo(string banco, string tipo, string numero, string campo)
    {
        var r = _validador.Validate(Valido() with { Banco = banco, TipoDeCuenta = tipo, NumeroDeCuenta = numero });

        r.IsValid.Should().BeFalse();
        r.Errors.Should().Contain(e => e.ErrorMessage.Contains(campo));
    }

    [Fact]
    public void Titular_nulo_o_incompleto_es_invalido()
    {
        _validador.Validate(Valido() with { Titular = null! }).IsValid.Should().BeFalse();
        _validador.Validate(Valido() with { Titular = new TitularDto("", "V-1") }).IsValid.Should().BeFalse();
    }

    [Fact]
    public void El_mensaje_de_error_no_contiene_el_numero_de_cuenta()
    {
        var r = _validador.Validate(Valido() with { Banco = "", NumeroDeCuenta = "01020000001234567891" });

        r.Errors.Should().NotContain(e => e.ErrorMessage.Contains("01020000001234567891"));
    }
}
