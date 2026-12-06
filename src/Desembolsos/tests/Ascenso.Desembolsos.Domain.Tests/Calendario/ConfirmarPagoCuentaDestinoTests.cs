using Ascenso.Desembolsos.Domain.Calendario;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>CA-41.6: el evento solo lleva la cuenta destino enmascarada (últimos 4 dígitos), nunca el número.</summary>
public class ConfirmarPagoCuentaDestinoTests
{
    [Fact]
    public void El_evento_lleva_la_cuenta_enmascarada_resuelta_al_confirmar()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = calendario.Desembolsos[0].Id;
        var pago = Pago(300m).ConCuentaDestino("**** 1234");

        Confirmar(calendario, id, pago).EsExito.Should().BeTrue();

        Pagados(calendario).Single().CuentaDestinoEnmascarada.Should().Be("**** 1234");
        calendario.Desembolsos.Single().Pago!.CuentaDestinoEnmascarada.Should().Be("**** 1234");
    }

    [Fact]
    public void El_comprobante_no_depende_de_la_cuenta_resuelta()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = calendario.Desembolsos[0].Id;
        var sinCuenta = Pago(300m);
        var otp = Otp(id, sinCuenta);

        var resultado = Confirmar(calendario, id, sinCuenta.ConCuentaDestino("**** 9999"), otp: otp);

        resultado.EsExito.Should().BeTrue();
    }

    [Fact]
    public void Sin_cuenta_resuelta_el_evento_la_deja_vacia()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));

        Confirmar(calendario, calendario.Desembolsos[0].Id, Pago(300m)).EsExito.Should().BeTrue();

        Pagados(calendario).Single().CuentaDestinoEnmascarada.Should().BeNull();
    }
}