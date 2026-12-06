using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>HU-43 paso 1: valida los datos del pago y, solo si son válidos, envía el código (FA-1, FA-2, FA-3, FA-6).</summary>
public class SolicitarConfirmacionDeDesembolsoHandlerTests
{
    private readonly EscenarioDeConfirmacion _e = new();

    private SolicitarConfirmacionDeDesembolsoHandler Handler() =>
        new(_e.Usuario, _e.PorDesembolso, _e.Otp, _e.Registro, _e.Reloj);

    private SolicitarConfirmacionDeDesembolso Comando(
        decimal? monto = 300m, string? referencia = "REF-0001", string? metodo = "Transferencia",
        DateOnly? fecha = null, bool conFecha = true, bool conDestinatario = true,
        bool parcial = false, string? moneda = "USD") =>
        new(_e.DesembolsoId.Valor,
            conFecha ? fecha ?? EscenarioDeConfirmacion.FechaDePago : null,
            monto, moneda, metodo, referencia,
            conDestinatario ? "Becario" : null,
            conDestinatario ? EscenarioDeConfirmacion.Becario.Valor : null,
            parcial);

    [Fact]
    public async Task Datos_validos_envian_el_codigo_ligado_a_la_huella_y_lo_registran()
    {
        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        var huella = HuellaDeConfirmacionDePago.Calcular(_e.DesembolsoId, _e.Pago(300m), false);
        await _e.Otp.Received(1).EmitirAsync(
            _e.Administrador.Valor, OperacionesSensibles.ConfirmarDesembolso, huella, Arg.Any<CancellationToken>());
        await _e.Registro.Received(1).RegistrarCodigoEnviadoAsync(
            EscenarioDeConfirmacion.Becario, _e.Administrador, RolesDeAscenso.AdministradorFinanciero,
            OperacionesSensibles.ConfirmarDesembolso, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task La_moneda_omitida_es_la_del_desembolso()
    {
        var resultado = await Handler().Handle(Comando(moneda: null), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _e.Otp.Received(1).EmitirAsync(
            Arg.Any<Guid>(), Arg.Any<string>(),
            HuellaDeConfirmacionDePago.Calcular(_e.DesembolsoId, _e.Pago(300m), false),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    public async Task FA_1_datos_incompletos_no_envian_el_codigo(
        bool conFecha, bool conReferencia, bool conMetodo, bool conDestinatario)
    {
        var cmd = Comando(
            referencia: conReferencia ? "REF-1" : "", metodo: conMetodo ? "Transferencia" : null,
            conFecha: conFecha, conDestinatario: conDestinatario);

        var resultado = await Handler().Handle(cmd, CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.DatosDePagoIncompletos");
        await NoSeEnvioCodigo();
    }

    [Fact]
    public async Task FA_1_sin_monto_no_envia_el_codigo()
    {
        var resultado = await Handler().Handle(Comando(monto: null), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.DatosDePagoIncompletos");
        await NoSeEnvioCodigo();
    }

    [Fact]
    public async Task CA_43_2_monto_mayor_al_programado_no_envia_el_codigo()
    {
        var resultado = await Handler().Handle(Comando(monto: 350m), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.MontoSuperaLoProgramado");
        await NoSeEnvioCodigo();
    }

    [Fact]
    public async Task FA_2_fecha_futura_no_envia_el_codigo()
    {
        var manana = DateOnly.FromDateTime(EscenarioDeConfirmacion.Ahora.Date).AddDays(1);

        var resultado = await Handler().Handle(Comando(fecha: manana), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.FechaDePagoFutura");
        await NoSeEnvioCodigo();
    }

    [Fact]
    public async Task FA_3_pago_parcial_sin_confirmar_la_diferencia_no_envia_el_codigo()
    {
        var resultado = await Handler().Handle(Comando(monto: 200m), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.PagoParcialSinConfirmar");
        await NoSeEnvioCodigo();
    }

    [Fact]
    public async Task FA_3_pago_parcial_confirmado_envia_un_codigo_ligado_a_esa_decision()
    {
        var resultado = await Handler().Handle(Comando(monto: 200m, parcial: true), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _e.Otp.Received(1).EmitirAsync(
            Arg.Any<Guid>(), Arg.Any<string>(),
            HuellaDeConfirmacionDePago.Calcular(_e.DesembolsoId, _e.Pago(200m), true),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Desembolso_que_ya_no_esta_Programado_no_envia_el_codigo()
    {
        _e.UsarProgramado(300m, EstadoDesembolso.Pagado);

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.YaProcesado");
        await NoSeEnvioCodigo();
    }

    [Fact]
    public async Task Desembolso_inexistente_devuelve_no_encontrado()
    {
        _e.SinCalendario();

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(Error.NoEncontrado("x").Codigo);
        await NoSeEnvioCodigo();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Solo_el_Administrador_financiero_con_2FA_puede_solicitarlo(bool tiene2Fa, bool esFinanzas)
    {
        _e.ComoUsuarioSinPermiso(tiene2Fa, esFinanzas);

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await NoSeEnvioCodigo();
        await _e.PorDesembolso.DidNotReceiveWithAnyArgs().ObtenerPorDesembolsoAsync(default, default);
    }

    [Fact]
    public async Task FA_6_reiniciar_la_confirmacion_envia_un_codigo_nuevo()
    {
        await Handler().Handle(Comando(), CancellationToken.None);
        await Handler().Handle(Comando(), CancellationToken.None);

        await _e.Otp.Received(2).EmitirAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Si_el_servicio_de_codigos_falla_no_registra_que_se_envio()
    {
        _e.Otp.EmitirAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<EmisionDeOtp>(OtpErrors.ServicioNoDisponible())));

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        await _e.Registro.DidNotReceiveWithAnyArgs().RegistrarCodigoEnviadoAsync(default, default, default!, default!, default);
    }

    private async Task NoSeEnvioCodigo()
    {
        await _e.Otp.DidNotReceiveWithAnyArgs().EmitirAsync(default, default!, default!, default);
        await _e.Registro.DidNotReceiveWithAnyArgs().RegistrarCodigoEnviadoAsync(default, default, default!, default!, default);
    }
}