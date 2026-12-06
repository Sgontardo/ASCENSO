using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>HU-43 FA-3 / CA-43.6 / INV-CAL-05: pago parcial.</summary>
public class ConfirmarPagoParcialTests
{
    private static (CalendarioDeDesembolsos Calendario, DesembolsoId Id) Programado300()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        return (calendario, calendario.Desembolsos[0].Id);
    }

    [Fact]
    public void CA_43_6_pago_parcial_deja_un_Pagado_de_200_y_un_Programado_de_100()
    {
        var (calendario, id) = Programado300();
        var fechaOriginal = calendario.Desembolsos[0].FechaProgramada;

        var resultado = Confirmar(calendario, id, Pago(200m), confirmaPagoParcial: true);

        resultado.EsExito.Should().BeTrue();
        calendario.Desembolsos.Should().HaveCount(2);

        var pagado = calendario.Desembolsos.Single(d => d.Id == id);
        pagado.Estado.Should().Be(EstadoDesembolso.Pagado);
        pagado.Monto.Should().Be(Usd(200m));

        var nuevo = calendario.Desembolsos.Single(d => d.Id != id);
        nuevo.Estado.Should().Be(EstadoDesembolso.Programado);
        nuevo.Monto.Should().Be(Usd(100m));
        nuevo.FechaProgramada.Should().Be(fechaOriginal);
        nuevo.DesembolsoOrigenId.Should().Be(id);
        nuevo.Destinatario.Should().Be(pagado.Destinatario);

        resultado.Valor.Pagado.Id.Should().Be(id);
        resultado.Valor.Diferencia!.Id.Should().Be(nuevo.Id);
    }

    [Fact]
    public void El_pago_parcial_registra_DesembolsoPagado_por_lo_pagado_y_programa_la_diferencia()
    {
        var (calendario, id) = Programado300();

        Confirmar(calendario, id, Pago(200m), confirmaPagoParcial: true);

        Pagados(calendario).Should().ContainSingle().Which.Monto.Should().Be(200m);
        calendario.EventosPendientes.OfType<DesembolsoProgramado>().Should().ContainSingle()
            .Which.Monto.Should().Be(100m);
    }

    [Fact]
    public void El_pago_parcial_no_cambia_el_total_comprometido_del_periodo()
    {
        var (calendario, id) = Programado300();

        Confirmar(calendario, id, Pago(200m), confirmaPagoParcial: true);

        calendario.Desembolsos
            .Where(d => d.Estado.CuentaEnElTope())
            .Sum(d => d.Monto.Monto).Should().Be(300m);
    }

    [Fact]
    public void Pago_parcial_sin_confirmar_la_diferencia_se_rechaza_sin_cambios()
    {
        var (calendario, id) = Programado300();
        var pago = Pago(200m);

        var resultado = Confirmar(calendario, id, pago, otp: Otp(id, pago), confirmaPagoParcial: false);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.PagoParcialSinConfirmar");
        calendario.Desembolsos.Should().ContainSingle().Which.Estado.Should().Be(EstadoDesembolso.Programado);
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void El_comprobante_queda_ligado_a_la_confirmacion_del_pago_parcial()
    {
        var (calendario, id) = Programado300();
        var pago = Pago(200m);

        // OTP emitido sin aceptar el parcial no sirve cuando luego se acepta: la huella incluye la decisión.
        var resultado = Confirmar(calendario, id, pago,
            otp: Otp(id, pago, confirmaPagoParcial: false), confirmaPagoParcial: true);

        resultado.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        calendario.Desembolsos.Should().ContainSingle();
    }

    [Fact]
    public void Pago_total_ignora_la_confirmacion_de_parcial_y_no_crea_diferencia()
    {
        var (calendario, id) = Programado300();

        var resultado = Confirmar(calendario, id, Pago(300m), confirmaPagoParcial: true);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Diferencia.Should().BeNull();
        calendario.Desembolsos.Should().ContainSingle();
    }
}
