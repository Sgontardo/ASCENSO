using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Domain.Tests.DatosDePago;

public class HuellaDeModificacionTests
{
    private static readonly BecarioId Becario = BecarioId.Nuevo();
    private static readonly ReglaDeCuenta Regla = new(20, null);

    private static DatosBancarios Bancarios(
        string ultimosCuatro = "1234", string idTitular = "BEC-001",
        string banco = "Banco Uno", TipoDeCuenta tipo = TipoDeCuenta.Ahorro)
    {
        var titular = TitularDeLaCuenta.Crear("Ana Pérez", idTitular).Valor;
        return DatosBancarios.Crear(banco, tipo, new string('1', 16) + ultimosCuatro, titular, Regla).Valor;
    }

    [Fact]
    public void HuellaDeModificacion_ConMismosDatos_EsDeterminista()
        => HuellaDeModificacion.Calcular(Becario, Bancarios(), false)
            .Should().Be(HuellaDeModificacion.Calcular(Becario, Bancarios(), false));

    [Fact]
    public void Cambia_con_cada_campo()
    {
        var baseH = HuellaDeModificacion.Calcular(Becario, Bancarios(), false);

        HuellaDeModificacion.Calcular(Becario, Bancarios("9876"), false).Should().NotBe(baseH);
        HuellaDeModificacion.Calcular(Becario, Bancarios(idTitular: "OTRA"), false).Should().NotBe(baseH);
        HuellaDeModificacion.Calcular(Becario, Bancarios(tipo: TipoDeCuenta.Corriente), false).Should().NotBe(baseH);
        HuellaDeModificacion.Calcular(Becario, Bancarios(), true).Should().NotBe(baseH);
        HuellaDeModificacion.Calcular(BecarioId.Nuevo(), Bancarios(), false).Should().NotBe(baseH);
    }

    [Fact]
    public void No_contiene_el_numero_de_cuenta()
        => HuellaDeModificacion.Calcular(Becario, Bancarios(), false)
            .Should().NotContain("1111111111111111");

    [Fact]
    public void Es_hex_de_64_caracteres()
        => HuellaDeModificacion.Calcular(Becario, Bancarios(), false)
            .Should().MatchRegex("^[0-9A-F]{64}$");
}
