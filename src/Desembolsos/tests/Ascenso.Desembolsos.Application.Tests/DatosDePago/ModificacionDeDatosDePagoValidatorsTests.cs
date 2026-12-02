using Ascenso.Desembolsos.Application.DatosDePago;

namespace Ascenso.Desembolsos.Application.Tests.DatosDePago;

public class ModificacionDeDatosDePagoValidatorsTests
{
    private const string Cuenta = "01020000009988779876";

    private static SolicitarModificacionDeDatosDePago SolicitudValida(
        bool comoFinanzas = false, Guid? becarioObjetivo = null) =>
        new(comoFinanzas, becarioObjetivo, "Banco Uno", "Corriente", Cuenta,
            new TitularDto("Ana Pérez", "V-12345678"), false);

    private static ConfirmarModificacionDeDatosDePago ConfirmacionValida(
        bool comoFinanzas = false, Guid? becarioObjetivo = null, string codigo = "654321") =>
        new(comoFinanzas, becarioObjetivo, "Banco Uno", "Corriente", Cuenta,
            new TitularDto("Ana Pérez", "V-12345678"), false, codigo);

    [Fact]
    public void Solicitud_valida_para_becario_y_finanzas_pasa()
    {
        var v = new SolicitarModificacionDeDatosDePagoValidator();
        v.Validate(SolicitudValida()).IsValid.Should().BeTrue();
        v.Validate(SolicitudValida(comoFinanzas: true, becarioObjetivo: Guid.NewGuid())).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Solicitud_finanzas_sin_becario_objetivo_falla()
    {
        var v = new SolicitarModificacionDeDatosDePagoValidator();
        var r = v.Validate(SolicitudValida(comoFinanzas: true, becarioObjetivo: null));
        r.IsValid.Should().BeFalse();
        r.Errors.Should().Contain(e => e.ErrorMessage.Contains("becario"));
    }

    [Theory]
    [InlineData("", "Ahorro", Cuenta, "banco")]
    [InlineData("Banco Uno", "", Cuenta, "tipo de cuenta")]
    [InlineData("Banco Uno", "Ahorro", "", "número de cuenta")]
    public void FA_1_Solicitud_con_campos_vacios_senala_el_campo(
        string banco, string tipo, string numero, string campo)
    {
        var v = new SolicitarModificacionDeDatosDePagoValidator();
        var r = v.Validate(SolicitudValida() with { Banco = banco, TipoDeCuenta = tipo, NumeroDeCuenta = numero });

        r.IsValid.Should().BeFalse();
        r.Errors.Should().Contain(e => e.ErrorMessage.Contains(campo));
    }

    [Fact]
    public void Confirmacion_sin_codigo_falla()
    {
        var v = new ConfirmarModificacionDeDatosDePagoValidator();
        var r = v.Validate(ConfirmacionValida(codigo: ""));

        r.IsValid.Should().BeFalse();
        r.Errors.Should().Contain(e => e.ErrorMessage.Contains("código de verificación"));
    }

    [Fact]
    public void Confirmacion_finanzas_sin_becario_objetivo_falla()
    {
        var v = new ConfirmarModificacionDeDatosDePagoValidator();
        v.Validate(ConfirmacionValida(comoFinanzas: true, becarioObjetivo: null)).IsValid.Should().BeFalse();
    }

    [Fact]
    public void ToString_no_filtra_numero_de_cuenta_ni_codigo()
    {
        var s = SolicitudValida();
        var c = ConfirmacionValida(codigo: "918273");

        s.ToString().Should().NotContain(Cuenta);
        c.ToString().Should().NotContain(Cuenta);
        c.ToString().Should().NotContain("918273");
    }
}
