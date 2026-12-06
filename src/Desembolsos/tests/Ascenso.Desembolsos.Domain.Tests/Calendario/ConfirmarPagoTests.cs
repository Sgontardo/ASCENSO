using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>HU-43: ConfirmarPago (CA-43.1, CA-43.2, CA-43.3, FA-1, FA-7, RN-11, RD-13).</summary>
public class ConfirmarPagoTests
{
    private static (CalendarioDeDesembolsos Calendario, DesembolsoId Id) Programado300()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        return (calendario, calendario.Desembolsos[0].Id);
    }

    [Fact]
    public void CA_43_1_confirma_el_pago_y_registra_DesembolsoPagado()
    {
        var (calendario, id) = Programado300();
        var pago = Pago(300m);

        var resultado = Confirmar(calendario, id, pago);

        resultado.EsExito.Should().BeTrue();
        var desembolso = calendario.Desembolsos.Single();
        desembolso.Estado.Should().Be(EstadoDesembolso.Pagado);
        desembolso.Pago.Should().Be(pago);
        desembolso.ConfirmadoEn.Should().Be(CalendarioDePrueba.Ahora);
        resultado.Valor.Pagado.Id.Should().Be(id);
        resultado.Valor.Diferencia.Should().BeNull();

        var evento = Pagados(calendario).Should().ContainSingle().Subject;
        evento.BecaId.Should().Be(CalendarioDePrueba.Beca);
        evento.BecarioId.Should().Be(DatosDePrueba.Becario);
        evento.DesembolsoId.Should().Be(id);
        evento.Monto.Should().Be(300m);
        evento.Moneda.Should().Be("USD");
        evento.Referencia.Should().Be("REF-0001");
        evento.DestinatarioId.Should().Be(DatosDePrueba.Becario.Valor);
        evento.ConfirmadoPor.Should().Be(Administrador);
        evento.OcurridoEn.Should().Be(CalendarioDePrueba.Ahora);
    }

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Activa)]
    [InlineData(EstadoDeBecaParaCalendario.Renovada)]
    public void Becas_Activa_o_Renovada_permiten_confirmar(EstadoDeBecaParaCalendario estado)
    {
        var (calendario, id) = Programado300();

        Confirmar(calendario, id, Pago(), Beca(estado)).EsExito.Should().BeTrue();
    }

    [Fact]
    public void CA_43_2_monto_mayor_al_programado_se_rechaza_sin_cambios()
    {
        var (calendario, id) = Programado300();

        var resultado = Confirmar(calendario, id, Pago(350m));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.MontoSuperaLoProgramado");
        SinCambios(calendario);
    }

    [Fact]
    public void Fecha_de_pago_futura_se_rechaza_sin_cambios()
    {
        var (calendario, id) = Programado300();
        var manana = DateOnly.FromDateTime(CalendarioDePrueba.Ahora.Date).AddDays(1);

        var resultado = Confirmar(calendario, id, Pago(fecha: manana));

        resultado.Error.Codigo.Should().Be("Desembolso.FechaDePagoFutura");
        SinCambios(calendario);
    }

    [Fact]
    public void Fecha_de_pago_de_hoy_es_valida()
    {
        var (calendario, id) = Programado300();
        var hoy = DateOnly.FromDateTime(CalendarioDePrueba.Ahora.Date);

        Confirmar(calendario, id, Pago(fecha: hoy)).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Moneda_distinta_a_la_del_desembolso_se_rechaza()
    {
        var (calendario, id) = Programado300();
        var euros = DatosDelPago.Crear(
            FechaDePago, Dinero.Crear(300m, "EUR").Valor, "Transferencia", "REF-1", Becario).Valor;

        var resultado = Confirmar(calendario, id, euros);

        resultado.Error.Codigo.Should().Be("Calendario.MonedaDistinta");
        SinCambios(calendario);
    }

    [Theory]
    [InlineData("sinFecha")]
    [InlineData("sinMonto")]
    [InlineData("sinMetodo")]
    [InlineData("sinReferencia")]
    [InlineData("sinDestinatario")]
    [InlineData("montoCero")]
    public void FA_1_datos_incompletos_no_forman_un_pago(string faltante)
    {
        var resultado = DatosDelPago.Crear(
            faltante == "sinFecha" ? null : FechaDePago,
            faltante == "sinMonto" ? null : Usd(faltante == "montoCero" ? 0m : 300m),
            faltante == "sinMetodo" ? "  " : "Transferencia",
            faltante == "sinReferencia" ? null : "REF-1",
            faltante == "sinDestinatario" ? null : Becario);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.DatosDePagoIncompletos");
    }

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Suspendida)]
    [InlineData(EstadoDeBecaParaCalendario.Revocada)]
    [InlineData(EstadoDeBecaParaCalendario.Concluida)]
    public void CA_43_3_beca_no_habilitada_no_confirma_e_informa_el_estado(EstadoDeBecaParaCalendario estado)
    {
        var (calendario, id) = Programado300();

        var resultado = Confirmar(calendario, id, Pago(), Beca(estado, "Incumplimiento"));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Calendario.BecaNoHabilitada");
        resultado.Error.Mensaje.Should().Contain(estado.ToString()).And.Contain("Incumplimiento");
        SinCambios(calendario);
    }

    [Fact]
    public void Sin_comprobante_otp_se_rechaza_sin_cambios()
    {
        var (calendario, id) = Programado300();

        var resultado = Confirmar(calendario, id, Pago(), sinOtp: true);

        resultado.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        SinCambios(calendario);
    }

    [Fact]
    public void Comprobante_de_otro_actor_se_rechaza()
    {
        var (calendario, id) = Programado300();
        var pago = Pago();

        var resultado = Confirmar(calendario, id, pago, otp: Otp(id, pago, actor: UsuarioId.Nuevo()));

        resultado.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        SinCambios(calendario);
    }

    [Fact]
    public void Comprobante_de_otra_operacion_se_rechaza()
    {
        var (calendario, id) = Programado300();
        var pago = Pago();

        var resultado = Confirmar(calendario, id, pago,
            otp: Otp(id, pago, operacion: OperacionesSensibles.ModificarDatosDePago));

        resultado.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        SinCambios(calendario);
    }

    [Fact]
    public void Comprobante_ligado_a_otros_datos_se_rechaza()
    {
        var (calendario, id) = Programado300();

        var resultado = Confirmar(calendario, id, Pago(300m), otp: Otp(id, Pago(300m, referencia: "OTRA")));

        resultado.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        SinCambios(calendario);
    }

    [Theory]
    [InlineData(EstadoDesembolso.Pagado)]
    [InlineData(EstadoDesembolso.Fallido)]
    [InlineData(EstadoDesembolso.Detenido)]
    [InlineData(EstadoDesembolso.Cancelado)]
    public void FA_7_desembolso_que_no_esta_Programado_devuelve_YaProcesado(EstadoDesembolso estado)
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, estado));
        var id = calendario.Desembolsos[0].Id;

        var resultado = Confirmar(calendario, id, Pago());

        resultado.Error.Codigo.Should().Be("Desembolso.YaProcesado");
        calendario.Desembolsos[0].Estado.Should().Be(estado);
        Pagados(calendario).Should().BeEmpty();
    }

    [Fact]
    public void Segunda_confirmacion_del_mismo_desembolso_no_tiene_efecto()
    {
        var (calendario, id) = Programado300();
        Confirmar(calendario, id, Pago()).EsExito.Should().BeTrue();

        var segunda = Confirmar(calendario, id, Pago());

        segunda.Error.Codigo.Should().Be("Desembolso.YaProcesado");
        Pagados(calendario).Should().ContainSingle();
    }

    [Fact]
    public void Desembolso_inexistente_en_el_calendario_falla()
    {
        var (calendario, _) = Programado300();
        var ajeno = DesembolsoId.Nuevo();

        var resultado = Confirmar(calendario, ajeno, Pago());

        resultado.Error.Codigo.Should().Be("Calendario.DesembolsoNoEncontrado");
    }

    private static void SinCambios(CalendarioDeDesembolsos calendario)
    {
        calendario.Desembolsos.Single().Estado.Should().Be(EstadoDesembolso.Programado);
        calendario.Desembolsos.Single().Pago.Should().BeNull();
        calendario.Desembolsos.Should().HaveCount(1);
        calendario.EventosPendientes.Should().BeEmpty();
    }
}
