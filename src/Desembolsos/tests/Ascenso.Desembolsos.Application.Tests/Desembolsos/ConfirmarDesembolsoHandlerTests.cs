using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>HU-43 paso 2: OTP → consulta a Seguimiento → bloqueo del calendario → ConfirmarPago.</summary>
public class ConfirmarDesembolsoHandlerTests
{
    private const string Codigo = "123456";
    private readonly EscenarioDeConfirmacion _e = new();

    public ConfirmarDesembolsoHandlerTests()
    {
        _e.DatosDePago.ObtenerPorBecarioAsync(Arg.Any<BecarioId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DatosDePagoDelBecario?>(DatosDelBecario("1234")));
        _e.Convenios.ObtenerAsync(Arg.Any<UniversidadId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(
                new DatosDePagoDelConvenio(EscenarioDeConfirmacion.Universidad, "Banco Uno", "**** 9876"))));
        BecaEnEstado(EstadoDeBecaParaCalendario.Activa);
    }

    private ConfirmarDesembolsoHandler Handler() =>
        new(_e.Usuario, _e.PorDesembolso, _e.Calendarios, _e.Otp, _e.Registro, _e.Becas,
            _e.DatosDePago, _e.Convenios, _e.Reloj);

    private ConfirmarDesembolso Comando(
        decimal? monto = 300m, bool parcial = false, string tipo = "Becario", Guid? destinatario = null,
        string? referencia = "REF-0001") =>
        new(_e.DesembolsoId.Valor, EscenarioDeConfirmacion.FechaDePago, monto, "USD", "Transferencia", referencia,
            tipo, destinatario ?? (tipo == "Becario"
                ? EscenarioDeConfirmacion.Becario.Valor
                : EscenarioDeConfirmacion.Universidad.Valor),
            parcial, Codigo);

    private static DatosDePagoDelBecario DatosDelBecario(string ultimosCuatro)
    {
        var titular = TitularDeLaCuenta.Crear("Ana Pérez", "BEC-001").Valor;
        var datos = DatosBancarios.Crear(
            "Banco Uno", TipoDeCuenta.Ahorro, new string('1', 16) + ultimosCuatro, titular, new ReglaDeCuenta(20, null)).Valor;
        return DatosDePagoDelBecario.Reconstituir(EscenarioDeConfirmacion.Becario, datos, false, EscenarioDeConfirmacion.Ahora);
    }

    private void OtpValido(DatosDelPago pago, bool parcial = false)
    {
        var huella = HuellaDeConfirmacionDePago.Calcular(_e.DesembolsoId, pago, parcial);
        var comprobante = new ComprobanteOtp(
            OperacionesSensibles.ConfirmarDesembolso, _e.Administrador.Valor, huella, EscenarioDeConfirmacion.Ahora);
        _e.Otp.ValidarAsync(_e.Administrador.Valor, OperacionesSensibles.ConfirmarDesembolso, huella, Codigo,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(comprobante)));
    }

    private void OtpFalla(Error error) =>
        _e.Otp.ValidarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<ComprobanteOtp>(error)));

    private void BecaEnEstado(EstadoDeBecaParaCalendario estado, string? motivo = null) =>
        _e.Becas.EstadoParaPagosAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(new EstadoBecaParaPagos(EscenarioDeConfirmacion.Beca, estado, motivo))));

    private IEnumerable<DesembolsoPagado> Pagados() => _e.Calendario.EventosPendientes.OfType<DesembolsoPagado>();

    // ---------- Camino feliz ----------

    [Fact]
    public async Task CA_43_1_confirma_el_pago_en_el_orden_OTP_Seguimiento_bloqueo_guardado()
    {
        OtpValido(_e.Pago(300m));

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Pagado.Estado.Should().Be("Pagado");
        resultado.Valor.Pagado.Id.Should().Be(_e.DesembolsoId.Valor);
        resultado.Valor.Diferencia.Should().BeNull();
        Pagados().Should().ContainSingle().Which.Monto.Should().Be(300m);

        Received.InOrder(() =>
        {
            _e.Otp.ValidarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Codigo, Arg.Any<CancellationToken>());
            _e.Becas.EstadoParaPagosAsync(EscenarioDeConfirmacion.Beca, Arg.Any<CancellationToken>());
            _e.PorDesembolso.ObtenerPorDesembolsoConBloqueoAsync(_e.DesembolsoId, Arg.Any<CancellationToken>());
            _e.Calendarios.ActualizarAsync(_e.Calendario, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task El_codigo_se_valida_contra_la_huella_de_los_datos_y_se_recorta()
    {
        OtpValido(_e.Pago(300m));
        var cmd = Comando() with { Codigo = $"  {Codigo} " };

        (await Handler().Handle(cmd, CancellationToken.None)).EsExito.Should().BeTrue();
    }

    // ---------- CA-41.6: datos de pago vigentes al confirmar ----------

    [Fact]
    public async Task CA_41_6_el_evento_lleva_la_cuenta_vigente_del_becario_al_confirmar()
    {
        _e.DatosDePago.ObtenerPorBecarioAsync(Arg.Any<BecarioId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DatosDePagoDelBecario?>(DatosDelBecario("5678")));
        OtpValido(_e.Pago(300m));

        await Handler().Handle(Comando(), CancellationToken.None);

        var vigente = DatosDelBecario("5678").Datos.Enmascarado();
        Pagados().Single().CuentaDestinoEnmascarada.Should().Be(vigente).And.EndWith("5678");
    }

    [Fact]
    public async Task Pago_a_la_universidad_se_resuelve_con_los_datos_del_convenio_del_destinatario_usado()
    {
        var destinatario = Destinatario.ParaUniversidad(EscenarioDeConfirmacion.Universidad);
        _e.UsarProgramado(300m, destino: destinatario);
        OtpValido(_e.Pago(300m, destinatario: destinatario));

        var resultado = await Handler().Handle(Comando(tipo: "UniversidadAliada"), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        var evento = Pagados().Single();
        evento.DestinatarioTipo.Should().Be("UniversidadAliada");
        evento.DestinatarioId.Should().Be(EscenarioDeConfirmacion.Universidad.Valor);
        evento.CuentaDestinoEnmascarada.Should().Be("**** 9876");
        await _e.DatosDePago.DidNotReceiveWithAnyArgs().ObtenerPorBecarioAsync(default, default);
    }

    [Fact]
    public async Task Cambio_a_universidad_no_consulta_el_convenio_ni_consume_otp()
    {
        var resultado = await Handler().Handle(Comando(tipo: "UniversidadAliada"), default);
        resultado.EsFallo.Should().BeTrue();
        await _e.Convenios.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default);
        await _e.Otp.DidNotReceiveWithAnyArgs().ValidarAsync(default, default!, default!, default!, default);
    }

    [Fact]
    public async Task Becario_sin_datos_de_pago_no_consume_el_codigo()
    {
        _e.DatosDePago.ObtenerPorBecarioAsync(Arg.Any<BecarioId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DatosDePagoDelBecario?>(null));

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Should().Be(CalendarioErrors.SinDatosDePago);
        await _e.Otp.DidNotReceiveWithAnyArgs().ValidarAsync(default, default!, default!, default!, default);
        await _e.Calendarios.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task Convenio_sin_datos_de_pago_no_consume_el_codigo()
    {
        _e.UsarProgramado(300m, destino: Destinatario.ParaUniversidad(EscenarioDeConfirmacion.Universidad));
        var error = new Error("Convenio.SinDatosDePago", "La universidad no tiene datos de pago.");
        _e.Convenios.ObtenerAsync(Arg.Any<UniversidadId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<DatosDePagoDelConvenio>(error)));

        var resultado = await Handler().Handle(Comando(tipo: "UniversidadAliada"), CancellationToken.None);

        resultado.Error.Should().Be(error);
        await _e.Otp.DidNotReceiveWithAnyArgs().ValidarAsync(default, default!, default!, default!, default);
    }

    // ---------- RD-13: estado de la beca ----------

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Revocada)]
    [InlineData(EstadoDeBecaParaCalendario.Suspendida)]
    public async Task CA_43_3_beca_no_habilitada_no_confirma_e_informa_el_estado(EstadoDeBecaParaCalendario estado)
    {
        OtpValido(_e.Pago(300m));
        BecaEnEstado(estado, "Incumplimiento");

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Calendario.BecaNoHabilitada");
        resultado.Error.Mensaje.Should().Contain(estado.ToString());
        await NadaGuardado();
    }

    [Fact]
    public async Task Seguimiento_caido_rechaza_el_pago_fail_closed()
    {
        OtpValido(_e.Pago(300m));
        _e.Becas.EstadoParaPagosAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<EstadoBecaParaPagos>(CalendarioErrors.EstadoDeBecaNoVerificable)));

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Should().Be(CalendarioErrors.EstadoDeBecaNoVerificable);
        await _e.PorDesembolso.DidNotReceiveWithAnyArgs().ObtenerPorDesembolsoConBloqueoAsync(default, default);
        await NadaGuardado();
    }

    [Fact]
    public async Task Una_excepcion_al_consultar_Seguimiento_tambien_falla_cerrado()
    {
        OtpValido(_e.Pago(300m));
        _e.Becas.EstadoParaPagosAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Throws(new HttpRequestException("timeout"));

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Should().Be(CalendarioErrors.EstadoDeBecaNoVerificable);
        await NadaGuardado();
    }

    // ---------- RN-11: código de verificación ----------

    [Theory]
    [InlineData("Otp.Vencido")]
    [InlineData("Otp.IntentosAgotados")]
    [InlineData("Otp.Incorrecto")]
    public async Task CA_43_4_y_FA_5_un_codigo_rechazado_deja_el_desembolso_Programado_y_registra_la_verificacion_fallida(
        string codigo)
    {
        var error = codigo == "Otp.Incorrecto" ? OtpErrors.Incorrecto(2)
            : codigo == "Otp.Vencido" ? OtpErrors.Vencido() : OtpErrors.IntentosAgotados();
        OtpFalla(error);

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Should().Be(error);
        await _e.Registro.Received(1).RegistrarVerificacionFallidaAsync(
            EscenarioDeConfirmacion.Becario, _e.Administrador, RolesDeAscenso.AdministradorFinanciero,
            codigo, Arg.Any<CancellationToken>());
        await _e.Becas.DidNotReceiveWithAnyArgs().EstadoParaPagosAsync(default, default);
        await NadaGuardado();
        _e.Calendario.Desembolsos.Single().Estado.Should().Be(EstadoDesembolso.Programado);
    }

    [Fact]
    public async Task Si_el_servicio_de_codigos_no_esta_disponible_no_se_registra_verificacion_fallida()
    {
        OtpFalla(OtpErrors.ServicioNoDisponible());

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        await _e.Registro.DidNotReceiveWithAnyArgs().RegistrarVerificacionFallidaAsync(default, default, default!, default!, default);
    }

    // ---------- Validaciones del dominio y pago parcial ----------

    [Fact]
    public async Task CA_43_2_monto_mayor_al_programado_se_rechaza_sin_guardar()
    {
        OtpValido(_e.Pago(350m));

        var resultado = await Handler().Handle(Comando(monto: 350m), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.MontoSuperaLoProgramado");
        await NadaGuardado();
    }

    [Fact]
    public async Task CA_43_6_pago_parcial_devuelve_el_pagado_y_la_diferencia_programada()
    {
        OtpValido(_e.Pago(200m), parcial: true);

        var resultado = await Handler().Handle(Comando(monto: 200m, parcial: true), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Pagado.Monto.Should().Be(200m);
        resultado.Valor.Diferencia.Should().NotBeNull();
        resultado.Valor.Diferencia!.Monto.Should().Be(100m);
        resultado.Valor.Diferencia.Estado.Should().Be("Programado");
        await _e.Calendarios.Received(1).ActualizarAsync(_e.Calendario, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FA_1_datos_incompletos_no_consumen_el_codigo()
    {
        var resultado = await Handler().Handle(Comando(referencia: ""), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Desembolso.DatosDePagoIncompletos");
        await _e.Otp.DidNotReceiveWithAnyArgs().ValidarAsync(default, default!, default!, default!, default);
    }

    // ---------- Concurrencia, acceso y existencia ----------

    [Fact]
    public async Task CA_43_5_la_segunda_confirmacion_informa_que_el_desembolso_ya_no_esta_Programado()
    {
        OtpValido(_e.Pago(300m));
        var handler = Handler();

        var primera = await handler.Handle(Comando(), CancellationToken.None);
        var segunda = await handler.Handle(Comando(), CancellationToken.None);

        primera.EsExito.Should().BeTrue();
        segunda.Error.Codigo.Should().Be("Desembolso.YaProcesado");
        await _e.Calendarios.Received(1).ActualizarAsync(Arg.Any<CalendarioDeDesembolsos>(), Arg.Any<CancellationToken>());
        Pagados().Should().ContainSingle();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Solo_el_Administrador_financiero_con_2FA_puede_confirmar(bool tiene2Fa, bool esFinanzas)
    {
        _e.ComoUsuarioSinPermiso(tiene2Fa, esFinanzas);

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _e.Otp.DidNotReceiveWithAnyArgs().ValidarAsync(default, default!, default!, default!, default);
        await NadaGuardado();
    }

    [Fact]
    public async Task Desembolso_inexistente_devuelve_no_encontrado_sin_consumir_el_codigo()
    {
        _e.SinCalendario();

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(Error.NoEncontrado("x").Codigo);
        await _e.Otp.DidNotReceiveWithAnyArgs().ValidarAsync(default, default!, default!, default!, default);
    }

    [Fact]
    public async Task Si_el_calendario_desaparece_entre_la_lectura_y_el_bloqueo_devuelve_no_encontrado()
    {
        OtpValido(_e.Pago(300m));
        _e.PorDesembolso.ObtenerPorDesembolsoConBloqueoAsync(Arg.Any<DesembolsoId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(null));

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(Error.NoEncontrado("x").Codigo);
        await NadaGuardado();
    }

    private async Task NadaGuardado()
    {
        await _e.Calendarios.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
        Pagados().Should().BeEmpty();
    }
}