using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.DatosDePago;

public class ConfirmarModificacionDeDatosDePagoHandlerTests
{
    private const string CuentaAnterior = "01020000001234561234";
    private const string CuentaNueva = "01020000009988779876";
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IDatosDePagoRepository _repo = Substitute.For<IDatosDePagoRepository>();
    private readonly IReglasDeCuentaPorBanco _reglas = Substitute.For<IReglasDeCuentaPorBanco>();
    private readonly IServicioOtp _otp = Substitute.For<IServicioOtp>();
    private readonly IRegistroDeSeguridad _seguridad = Substitute.For<IRegistroDeSeguridad>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    private readonly BecarioId _becarioId = BecarioId.Nuevo();
    private readonly UsuarioId _usuarioBecarioId = UsuarioId.Nuevo();
    private readonly ReglaDeCuenta _regla = new(20, null);
    private DatosDePagoDelBecario _existente = null!;

    public ConfirmarModificacionDeDatosDePagoHandlerTests()
    {
        ConfigurarComoBecario();
        _reloj.Ahora.Returns(Ahora);
        _reglas.ObtenerAsync("Banco Uno", Arg.Any<CancellationToken>()).Returns(_regla);

        var titular = TitularDeLaCuenta.Crear("Ana Pérez", "V-12345678").Valor;
        var anteriores = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, CuentaAnterior, titular, _regla).Valor;
        _existente = DatosDePagoDelBecario.Reconstituir(
            _becarioId, anteriores, false, T0, identificacionDelBecario: "V-12345678");
        _repo.ObtenerParaActualizarAsync(_becarioId, Arg.Any<CancellationToken>()).Returns(_existente);
    }

    private void ConfigurarComoBecario()
    {
        _usuario.UsuarioId.Returns(_usuarioBecarioId);
        _usuario.BecarioId.Returns((BecarioId?)_becarioId);
        _usuario.Identificacion.Returns("V-12345678");
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(true);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(false);
        _usuario.Tiene2FA.Returns(false);
    }

    private ConfirmarModificacionDeDatosDePagoHandler Handler() =>
        new(_usuario, _repo, _reglas, _otp, _seguridad, _reloj);

    private static ConfirmarModificacionDeDatosDePago Comando(
        bool comoFinanzas = false,
        Guid? becarioObjetivo = null,
        string numero = CuentaNueva,
        string idTitular = "V-12345678",
        bool confirma = false,
        string codigo = "123456") =>
        new(comoFinanzas, becarioObjetivo, "Banco Uno", "Corriente", numero,
            new TitularDto("Ana Pérez", idTitular), confirma, codigo);

    private string HuellaDe(ConfirmarModificacionDeDatosDePago cmd)
    {
        var titular = TitularDeLaCuenta.Crear(cmd.Titular.Nombre, cmd.Titular.Identificacion).Valor;
        var datos = DatosBancarios.Crear(cmd.Banco, TipoDeCuenta.Corriente, cmd.NumeroDeCuenta, titular, _regla).Valor;
        return HuellaDeModificacion.Calcular(_becarioId, datos, cmd.ConfirmaTitularTercero);
    }

    [Fact]
    public async Task CA_41_1_Confirmacion_valida_modifica_actualiza_y_enmascara()
    {
        var cmd = Comando();
        var huella = HuellaDe(cmd);
        _otp.ValidarAsync(_usuarioBecarioId.Valor, OperacionesSensibles.ModificarDatosDePago, huella, "123456", Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ComprobanteOtp(OperacionesSensibles.ModificarDatosDePago, _usuarioBecarioId.Valor, huella, Ahora)));

        var r = await Handler().Handle(cmd, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.NumeroEnmascarado.Should().Be("•••• 9876");
        r.Valor.TipoDeCuenta.Should().Be("Corriente");
        _existente.Historial.Should().ContainSingle();
        _existente.Historial[0].Datos.UltimosCuatro().Should().Be("1234");

        await _repo.Received(1).ActualizarAsync(_existente, Arg.Any<CancellationToken>());
        await _seguridad.DidNotReceiveWithAnyArgs().RegistrarVerificacionFallidaAsync(default, default, default!, default!, default);
    }

    [Fact]
    public async Task CA_41_5_Finanzas_con_2FA_modifica_datos_del_becario()
    {
        var adminId = UsuarioId.Nuevo();
        _usuario.UsuarioId.Returns(adminId);
        _usuario.BecarioId.Returns((BecarioId?)null);
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(false);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(true);

        var cmd = Comando(comoFinanzas: true, becarioObjetivo: _becarioId.Valor);
        var huella = HuellaDe(cmd);
        _otp.ValidarAsync(adminId.Valor, OperacionesSensibles.ModificarDatosDePago, huella, "123456", Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ComprobanteOtp(OperacionesSensibles.ModificarDatosDePago, adminId.Valor, huella, Ahora)));

        var r = await Handler().Handle(cmd, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        _existente.EventosPendientes.OfType<DatosDePagoModificados>().Single()
            .ActorRol.Should().Be(RolesDeAscenso.AdministradorFinanciero);
        await _repo.Received(1).ActualizarAsync(_existente, Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(ErroresDeOtp))]
    public async Task Fallo_de_OTP_registra_VerificacionFallida_y_no_actualiza(Error errorOtp)
    {
        var cmd = Comando();
        _otp.ValidarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<ComprobanteOtp>(errorOtp));

        var r = await Handler().Handle(cmd, CancellationToken.None);

        r.Error.Should().Be(errorOtp);
        await _seguridad.Received(1).RegistrarVerificacionFallidaAsync(
            _becarioId, _usuarioBecarioId, RolesDeAscenso.Becario, errorOtp.Codigo, Arg.Any<CancellationToken>());
        await _repo.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task Servicio_OTP_caido_no_registra_VerificacionFallida()
    {
        var cmd = Comando();
        _otp.ValidarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<ComprobanteOtp>(OtpErrors.ServicioNoDisponible()));

        var r = await Handler().Handle(cmd, CancellationToken.None);

        r.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        await _seguridad.DidNotReceiveWithAnyArgs().RegistrarVerificacionFallidaAsync(default, default, default!, default!, default);
        await _repo.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    public static IEnumerable<object[]> ErroresDeOtp()
    {
        yield return new object[] { OtpErrors.Incorrecto(2) };
        yield return new object[] { OtpErrors.Vencido() };
        yield return new object[] { OtpErrors.IntentosAgotados() };
        yield return new object[] { OtpErrors.YaUsado() };
        yield return new object[] { OtpErrors.NoSolicitado() };
    }

    [Fact]
    public async Task Comprobante_de_otro_actor_o_de_otra_huella_se_rechaza_sin_actualizar()
    {
        var cmd = Comando();
        var otraHuella = new string('A', 64);
        _otp.ValidarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ComprobanteOtp(OperacionesSensibles.ModificarDatosDePago, _usuarioBecarioId.Valor, otraHuella, Ahora)));

        var r = await Handler().Handle(cmd, CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        await _repo.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task Rol_sin_permiso_o_finanzas_sin_2FA_recibe_AccesoDenegado()
    {
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(false);

        var r = await Handler().Handle(
            Comando(comoFinanzas: true, becarioObjetivo: _becarioId.Valor), CancellationToken.None);

        r.Error.Should().Be(Error.AccesoDenegado);
        await _otp.DidNotReceiveWithAnyArgs().ValidarAsync(default, default!, default!, default!, default);
    }
}
