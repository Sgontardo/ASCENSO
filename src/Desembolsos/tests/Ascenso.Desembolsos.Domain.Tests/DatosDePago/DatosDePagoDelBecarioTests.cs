using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Domain.Tests.DatosDePago;

public class DatosDePagoDelBecarioTests
{
    private const string CuentaValida = "01020000001234567891";
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);
    private static readonly ReglaDeCuenta Regla20 = new(20, null);

    private static DatosBancarios Datos(string identificacionTitular = "V-12345678") =>
        DatosBancarios.Crear(
            "Banco Uno", TipoDeCuenta.Ahorro, CuentaValida,
            TitularDeLaCuenta.Crear("Ana Pérez", identificacionTitular).Valor, Regla20).Valor;

    [Fact]
    public void CA_40_1_Registro_valido_emite_un_unico_evento_con_solo_los_ultimos_cuatro()
    {
        var becarioId = BecarioId.Nuevo();

        var r = DatosDePagoDelBecario.Registrar(becarioId, "V-12345678", Datos(), false, Ahora);

        r.EsExito.Should().BeTrue();
        r.Valor.BecarioId.Should().Be(becarioId);
        r.Valor.TitularTerceroConfirmado.Should().BeFalse();

        var evento = r.Valor.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DatosDePagoRegistrados>().Subject;
        evento.BecarioId.Should().Be(becarioId);
        evento.UltimosCuatro.Should().Be("7891");
        evento.TitularTerceroConfirmado.Should().BeFalse();
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void CA_40_4_El_evento_nunca_contiene_el_numero_completo()
    {
        var r = DatosDePagoDelBecario.Registrar(BecarioId.Nuevo(), "V-12345678", Datos(), false, Ahora);

        var evento = r.Valor.EventosPendientes.Single();
        evento.ToString().Should().NotContain(CuentaValida);
    }

    [Fact]
    public void FA_2_Titular_distinto_sin_confirmacion_se_rechaza()
    {
        var r = DatosDePagoDelBecario.Registrar(
            BecarioId.Nuevo(), "V-99999999", Datos("V-12345678"), false, Ahora);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("DatosDePago.TitularTerceroSinConfirmar");
    }

    [Fact]
    public void FA_2_Titular_distinto_con_confirmacion_se_registra_con_la_confirmacion()
    {
        var r = DatosDePagoDelBecario.Registrar(
            BecarioId.Nuevo(), "V-99999999", Datos("V-12345678"), true, Ahora);

        r.EsExito.Should().BeTrue();
        r.Valor.TitularTerceroConfirmado.Should().BeTrue();
        r.Valor.EventosPendientes.Single().Should().BeOfType<DatosDePagoRegistrados>()
            .Which.TitularTerceroConfirmado.Should().BeTrue();
    }

    [Theory]
    [InlineData("v12345678")]
    [InlineData(" V-12.345.678 ")]
    public void La_identificacion_se_compara_normalizada(string identificacionDelBecario)
    {
        var r = DatosDePagoDelBecario.Registrar(
            BecarioId.Nuevo(), identificacionDelBecario, Datos("V-12345678"), false, Ahora);

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public void Titular_propio_no_marca_confirmacion_de_tercero_aunque_venga_confirmada()
    {
        var r = DatosDePagoDelBecario.Registrar(
            BecarioId.Nuevo(), "V-12345678", Datos("V-12345678"), true, Ahora);

        r.Valor.TitularTerceroConfirmado.Should().BeFalse();
    }

    [Fact]
    public void Un_registro_rechazado_no_deja_eventos_ni_agregado()
    {
        var r = DatosDePagoDelBecario.Registrar(
            BecarioId.Nuevo(), "V-99999999", Datos("V-12345678"), false, Ahora);

        r.EsFallo.Should().BeTrue();
        // No hay Valor accesible: el agregado no llegó a existir.
        var acceso = () => r.Valor;
        acceso.Should().Throw<InvalidOperationException>();
    }
}
