using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.DatosDePago;

public class SolicitarModificacionDeDatosDePagoHandlerTests
{
    private const string CuentaAnterior = "01020000001234561234";
    private const string CuentaNueva = "01020000009988779876";
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Vence = new(2026, 11, 30, 10, 5, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IDatosDePagoRepository _repo = Substitute.For<IDatosDePagoRepository>();
    private readonly IReglasDeCuentaPorBanco _reglas = Substitute.For<IReglasDeCuentaPorBanco>();
    private readonly IServicioOtp _otp = Substitute.For<IServicioOtp>();
    private readonly IRegistroDeSeguridad _seguridad = Substitute.For<IRegistroDeSeguridad>();

    private readonly BecarioId _becarioId = BecarioId.Nuevo();
    private readonly UsuarioId _usuarioBecarioId = UsuarioId.Nuevo();

    public SolicitarModificacionDeDatosDePagoHandlerTests()
    {
        ConfigurarComoBecario();

        var regla = new ReglaDeCuenta(20, null);
        _reglas.ObtenerAsync("Banco Uno", Arg.Any<CancellationToken>()).Returns(regla);

        var titular = TitularDeLaCuenta.Crear("Ana Pérez", "V-12345678").Valor;
        var anteriores = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, CuentaAnterior, titular, regla).Valor;
        var existente = DatosDePagoDelBecario.Reconstituir(
            _becarioId, anteriores, false, T0, identificacionDelBecario: "V-12345678");
        _repo.ObtenerPorBecarioAsync(_becarioId, Arg.Any<CancellationToken>()).Returns(existente);

        _otp.EmitirAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new EmisionDeOtp(Vence)));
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

    private SolicitarModificacionDeDatosDePagoHandler Handler() =>
        new(_usuario, _repo, _reglas, _otp, _seguridad);

    private static SolicitarModificacionDeDatosDePago Comando(
        bool comoFinanzas = false,
        Guid? becarioObjetivo = null,
        string banco = "Banco Uno",
        string tipo = "Corriente",
        string numero = CuentaNueva,
        string idTitular = "V-12345678",
        bool confirma = false) =>
        new(comoFinanzas, becarioObjetivo, banco, tipo, numero, new TitularDto("Ana Pérez", idTitular), confirma);

    [Fact]
    public async Task Caso_valido_becario_emite_otp_con_huella_y_registra_CodigoDeVerificacionEnviado()
    {
        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.VenceEn.Should().Be(Vence);

        await _otp.Received(1).EmitirAsync(
            _usuarioBecarioId.Valor,
            OperacionesSensibles.ModificarDatosDePago,
            Arg.Is<string>(h => h.Length == 64),
            Arg.Any<CancellationToken>());

        await _seguridad.Received(1).RegistrarCodigoEnviadoAsync(
            _becarioId, _usuarioBecarioId, RolesDeAscenso.Becario,
            OperacionesSensibles.ModificarDatosDePago, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FA_1_Formato_invalido_no_envia_codigo_ni_registra_bitacora()
    {
        var r = await Handler().Handle(Comando(numero: "12345"), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.FormatoDeCuentaInvalido");
        await _otp.DidNotReceiveWithAnyArgs().EmitirAsync(default, default!, default!, default);
        await _seguridad.DidNotReceiveWithAnyArgs().RegistrarCodigoEnviadoAsync(default, default, default!, default!, default);
    }

    [Fact]
    public async Task Mismos_datos_se_rechazan_sin_emitir_otp()
    {
        var r = await Handler().Handle(
            Comando(tipo: "Ahorro", numero: CuentaAnterior), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.SinCambios");
        await _otp.DidNotReceiveWithAnyArgs().EmitirAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Sin_datos_previos_devuelve_NoEncontrado_sin_emitir_otp()
    {
        _repo.ObtenerPorBecarioAsync(_becarioId, Arg.Any<CancellationToken>()).Returns((DatosDePagoDelBecario?)null);

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.NoEncontrado");
        await _otp.DidNotReceiveWithAnyArgs().EmitirAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Finanzas_con_2FA_emite_otp_para_su_propio_actorId()
    {
        var adminId = UsuarioId.Nuevo();
        _usuario.UsuarioId.Returns(adminId);
        _usuario.BecarioId.Returns((BecarioId?)null);
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(false);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(true);

        var r = await Handler().Handle(
            Comando(comoFinanzas: true, becarioObjetivo: _becarioId.Valor), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await _otp.Received(1).EmitirAsync(
            adminId.Valor, OperacionesSensibles.ModificarDatosDePago,
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _seguridad.Received(1).RegistrarCodigoEnviadoAsync(
            _becarioId, adminId, RolesDeAscenso.AdministradorFinanciero,
            OperacionesSensibles.ModificarDatosDePago, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Finanzas_sin_2FA_o_becario_con_ComoFinanzas_recibe_AccesoDenegado()
    {
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(false);

        var rSin2FA = await Handler().Handle(
            Comando(comoFinanzas: true, becarioObjetivo: _becarioId.Valor), CancellationToken.None);
        rSin2FA.Error.Should().Be(Error.AccesoDenegado);

        ConfigurarComoBecario();
        _usuario.Tiene2FA.Returns(true); // aunque tenga 2FA, no es AdministradorFinanciero
        var rBecarioSuplantando = await Handler().Handle(
            Comando(comoFinanzas: true, becarioObjetivo: _becarioId.Valor), CancellationToken.None);
        rBecarioSuplantando.Error.Should().Be(Error.AccesoDenegado);

        await _otp.DidNotReceiveWithAnyArgs().EmitirAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Si_emision_de_otp_falla_no_registra_CodigoDeVerificacionEnviado()
    {
        _otp.EmitirAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<EmisionDeOtp>(Error.Conflicto("No disponible")));

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        await _seguridad.DidNotReceiveWithAnyArgs().RegistrarCodigoEnviadoAsync(default, default, default!, default!, default);
    }
}
