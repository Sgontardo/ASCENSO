using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Domain.Tests.DatosDePago;

public class DatosBancariosTests
{
    private static readonly ReglaDeCuenta Regla20 = new(20, null);
    private const string CuentaValida = "01020000001234567891"; // 20 dígitos
    private static TitularDeLaCuenta Titular() =>
        TitularDeLaCuenta.Crear("Ana Pérez", "V-12345678").Valor;

    [Fact]
    public void CA_40_1_Datos_completos_y_validos_se_crean()
    {
        var r = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, CuentaValida, Titular(), Regla20);

        r.EsExito.Should().BeTrue();
        r.Valor.Banco.Should().Be("Banco Uno");
        r.Valor.TipoDeCuenta.Should().Be(TipoDeCuenta.Ahorro);
    }

    [Theory]
    [InlineData(null, "banco")]
    [InlineData("   ", "banco")]
    public void FA_1_Sin_banco_se_rechaza_y_senala_el_campo(string? banco, string campo)
    {
        var r = DatosBancarios.Crear(banco, TipoDeCuenta.Ahorro, CuentaValida, Titular(), Regla20);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("DatosDePago.DatosIncompletos");
        r.Error.Mensaje.Should().Contain(campo);
    }

    [Fact]
    public void FA_1_Sin_tipo_de_cuenta_se_rechaza()
    {
        var r = DatosBancarios.Crear("Banco Uno", null, CuentaValida, Titular(), Regla20);

        r.Error.Codigo.Should().Be("DatosDePago.DatosIncompletos");
        r.Error.Mensaje.Should().Contain("tipo de cuenta");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FA_1_Sin_numero_de_cuenta_se_rechaza(string? numero)
    {
        var r = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, numero, Titular(), Regla20);

        r.Error.Codigo.Should().Be("DatosDePago.DatosIncompletos");
        r.Error.Mensaje.Should().Contain("número de cuenta");
    }

    [Fact]
    public void FA_1_Sin_titular_se_rechaza()
    {
        var r = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, CuentaValida, null, Regla20);

        r.Error.Codigo.Should().Be("DatosDePago.DatosIncompletos");
        r.Error.Mensaje.Should().Contain("titular");
    }

    [Fact]
    public void CA_40_2_Cuenta_de_15_digitos_para_banco_de_20_se_rechaza()
    {
        var r = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, "010200000012345", Titular(), Regla20);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("DatosDePago.FormatoDeCuentaInvalido");
    }

    [Fact]
    public void Cuenta_con_letras_se_rechaza()
    {
        var r = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, "0102000000123456789X", Titular(), Regla20);

        r.Error.Codigo.Should().Be("DatosDePago.FormatoDeCuentaInvalido");
    }

    [Fact]
    public void Cuenta_que_no_cumple_el_patron_del_banco_se_rechaza()
    {
        var regla = new ReglaDeCuenta(20, "^0102");
        var r = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, "99990000001234567891", Titular(), regla);

        r.Error.Codigo.Should().Be("DatosDePago.FormatoDeCuentaInvalido");
    }

    [Fact]
    public void Enmascarado_y_ultimos_cuatro_no_revelan_el_numero()
    {
        var datos = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, CuentaValida, Titular(), Regla20).Valor;

        datos.UltimosCuatro().Should().Be("7891");
        datos.Enmascarado().Should().Be("•••• 7891");
        datos.Enmascarado().Should().NotContain(CuentaValida);
    }

    [Fact]
    public void Titular_recorta_espacios_y_exige_nombre_e_identificacion()
    {
        var ok = TitularDeLaCuenta.Crear("  Ana Pérez ", " V-12345678 ");
        ok.Valor.Nombre.Should().Be("Ana Pérez");
        ok.Valor.Identificacion.Should().Be("V-12345678");

        TitularDeLaCuenta.Crear("", "V-1").EsFallo.Should().BeTrue();
        TitularDeLaCuenta.Crear("Ana", "  ").EsFallo.Should().BeTrue();
    }
}
