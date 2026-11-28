using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.DatosDePago;

public class RegistrarDatosDePagoHandlerTests
{
    private const string Cuenta = "01020000001234567891";
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IDatosDePagoRepository _repo = Substitute.For<IDatosDePagoRepository>();
    private readonly IConsultaEstadoBeca _becas = Substitute.For<IConsultaEstadoBeca>();
    private readonly IReglasDeCuentaPorBanco _reglas = Substitute.For<IReglasDeCuentaPorBanco>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    private readonly BecarioId _becarioId = BecarioId.Nuevo();
    private readonly BecaId _becaId = BecaId.Nuevo();

    public RegistrarDatosDePagoHandlerTests()
    {
        _usuario.BecarioId.Returns((BecarioId?)_becarioId);
        _usuario.Identificacion.Returns("V-12345678");
        _reloj.Ahora.Returns(Ahora);

        _repo.ExisteParaBecarioAsync(Arg.Any<BecarioId>(), Arg.Any<CancellationToken>()).Returns(false);
        _becas.ObtenerAsync(_becaId, Arg.Any<CancellationToken>())
            .Returns(new InformacionDeBeca(_becarioId, EstadoDeLaBeca.Activa));
        _reglas.ObtenerAsync("Banco Uno", Arg.Any<CancellationToken>())
            .Returns(new ReglaDeCuenta(20, null));
    }

    private RegistrarDatosDePagoHandler Handler() =>
        new(_usuario, _repo, _becas, _reglas, _reloj);

    private RegistrarDatosDePago Comando(
        string banco = "Banco Uno",
        string tipo = "Ahorro",
        string numero = Cuenta,
        string identificacionTitular = "V-12345678",
        bool confirma = false) =>
        new(_becaId.Valor, banco, tipo, numero, new TitularDto("Ana Pérez", identificacionTitular), confirma);

    [Fact]
    public async Task CA_40_1_Caso_feliz_guarda_y_devuelve_solo_el_dto_enmascarado()
    {
        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.NumeroEnmascarado.Should().Be("•••• 7891");
        r.Valor.Banco.Should().Be("Banco Uno");
        r.Valor.TipoDeCuenta.Should().Be("Ahorro");
        r.Valor.RegistradoEn.Should().Be(Ahora);
        r.Valor.ToString().Should().NotContain(Cuenta);

        await _repo.Received(1).AgregarAsync(
            Arg.Is<DatosDePagoDelBecario>(d => d.BecarioId == _becarioId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Usuario_sin_BecarioId_en_el_token_se_rechaza_sin_consultar_nada()
    {
        _usuario.BecarioId.Returns((BecarioId?)null);

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.Error.Should().Be(Error.AccesoDenegado);
        await _becas.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default);
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task CA_40_3_Segundo_registro_devuelve_YaRegistrados_y_no_guarda()
    {
        _repo.ExisteParaBecarioAsync(_becarioId, Arg.Any<CancellationToken>()).Returns(true);

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.YaRegistrados");
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Beca_inexistente_devuelve_NoEncontrado()
    {
        _becas.ObtenerAsync(_becaId, Arg.Any<CancellationToken>()).Returns((InformacionDeBeca?)null);

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Beca_de_otro_becario_devuelve_AccesoDenegado()
    {
        _becas.ObtenerAsync(_becaId, Arg.Any<CancellationToken>())
            .Returns(new InformacionDeBeca(BecarioId.Nuevo(), EstadoDeLaBeca.Activa));

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.Error.Should().Be(Error.AccesoDenegado);
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Beca_Otorgada_permite_registrar()
    {
        _becas.ObtenerAsync(_becaId, Arg.Any<CancellationToken>())
            .Returns(new InformacionDeBeca(_becarioId, EstadoDeLaBeca.Otorgada));

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData(EstadoDeLaBeca.Suspendida)]
    [InlineData(EstadoDeLaBeca.Concluida)]
    [InlineData(EstadoDeLaBeca.Revocada)]
    public async Task Beca_que_no_permite_registrar_se_rechaza_e_informa_el_estado(EstadoDeLaBeca estado)
    {
        _becas.ObtenerAsync(_becaId, Arg.Any<CancellationToken>())
            .Returns(new InformacionDeBeca(_becarioId, estado));

        var r = await Handler().Handle(Comando(), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.BecaNoPermiteRegistro");
        r.Error.Mensaje.Should().Contain(estado.ToString());
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Banco_sin_regla_devuelve_Validacion()
    {
        _reglas.ObtenerAsync("Banco Dos", Arg.Any<CancellationToken>()).Returns((ReglaDeCuenta?)null);

        var r = await Handler().Handle(Comando(banco: "Banco Dos"), CancellationToken.None);

        r.Error.Codigo.Should().Be("Validacion.Datos");
        r.Error.Mensaje.Should().Contain("Banco Dos");
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Tipo_de_cuenta_desconocido_devuelve_Validacion()
    {
        var r = await Handler().Handle(Comando(tipo: "Premium"), CancellationToken.None);

        r.Error.Codigo.Should().Be("Validacion.Datos");
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task CA_40_2_Cuenta_con_formato_invalido_propaga_el_error_del_dominio()
    {
        var r = await Handler().Handle(Comando(numero: "010200000012345"), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.FormatoDeCuentaInvalido");
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task FA_2_Titular_distinto_al_del_token_sin_confirmar_se_rechaza()
    {
        var r = await Handler().Handle(Comando(identificacionTitular: "V-99999999"), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.TitularTerceroSinConfirmar");
        await _repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task FA_2_Titular_distinto_con_confirmacion_se_guarda()
    {
        var r = await Handler().Handle(
            Comando(identificacionTitular: "V-99999999", confirma: true), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.TitularTerceroConfirmado.Should().BeTrue();
    }

    [Fact]
    public void ToString_del_comando_no_revela_el_numero_de_cuenta()
    {
        var cmd = new RegistrarDatosDePago(Guid.NewGuid(), "Banco Uno", "Ahorro",
            "01020000001234567891", new TitularDto("Ana", "V-1"), false);

        cmd.ToString().Should().NotContain("01020000001234567891");
    }
}
