using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Verificacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Verificacion;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Verificacion;

public class ManejadoresDeVerificacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();

    private readonly ICodigosDeVerificacionRepository _codigos = Substitute.For<ICodigosDeVerificacionRepository>();
    private readonly IDirectorioDeCuentas _cuentas = Substitute.For<IDirectorioDeCuentas>();
    private readonly IEnvioDeCodigo _envio = Substitute.For<IEnvioDeCodigo>();
    private readonly ManejadoresDeVerificacion _manejadores;

    public ManejadoresDeVerificacionTests()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        _cuentas.CorreoDeAsync(Arg.Any<UsuarioId>(), Arg.Any<CancellationToken>()).Returns(Result.Exito<string?>("becario@prueba.test"));
        _envio.EnviarAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(Result.Exito());
        _codigos.VigentesAsync(default, default!, default!, default).ReturnsForAnyArgs(Array.Empty<CodigoDeVerificacion>());
        _manejadores = new ManejadoresDeVerificacion(_codigos, _cuentas, _envio, reloj);
    }

    private static EmitirCodigoDeVerificacion Emision => new(Actor, "ConfirmarDesembolso", "huella-1");

    [Fact]
    public async Task Emitir_GuardaElCodigoYLoEnviaAlCorreoDeLaCuenta()
    {
        var resultado = await _manejadores.Handle(Emision, default);

        resultado.Valor.VenceEn.Should().Be(Ahora.AddMinutes(5));
        _codigos.Received(1).Agregar(Arg.Is<CodigoDeVerificacion>(c => c.ActorId.Valor == Actor && c.Operacion == "ConfirmarDesembolso"));
        await _envio.Received(1).EnviarAsync("becario@prueba.test", Arg.Is<string>(c => c.Length == 6), "ConfirmarDesembolso",
            Ahora.AddMinutes(5), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Emitir_ReemplazaAlCodigoAnteriorDeLaMismaOperacion()
    {
        var anterior = CodigoDeVerificacion.Emitir(new UsuarioId(Actor), "ConfirmarDesembolso", "huella-1", Ahora.AddMinutes(-1)).Valor.Codigo;
        _codigos.VigentesAsync(new UsuarioId(Actor), "ConfirmarDesembolso", "huella-1", Arg.Any<CancellationToken>())
            .Returns(new[] { anterior });

        await _manejadores.Handle(Emision, default);

        anterior.Estado.Should().Be(EstadoDeCodigo.Reemplazado);
    }

    [Fact]
    public async Task Emitir_ConCincoCodigosEnQuinceMinutos_PideEsperar()
    {
        _codigos.EmitidosDesdeAsync(new UsuarioId(Actor), Ahora.AddMinutes(-15), Arg.Any<CancellationToken>()).Returns(5);

        (await _manejadores.Handle(Emision, default)).Error.Should().Be(VerificacionErrors.DemasiadasSolicitudes);
        _codigos.DidNotReceive().Agregar(Arg.Any<CodigoDeVerificacion>());
    }

    [Fact]
    public async Task Emitir_SinCorreoEnLaCuenta_NoEmite()
    {
        _cuentas.CorreoDeAsync(Arg.Any<UsuarioId>(), Arg.Any<CancellationToken>()).Returns(Result.Exito<string?>(null));

        (await _manejadores.Handle(Emision, default)).Error.Should().Be(VerificacionErrors.SinCorreo);
        _codigos.DidNotReceive().Agregar(Arg.Any<CodigoDeVerificacion>());
    }

    [Fact]
    public async Task Emitir_SiElCorreoFalla_ElComandoFallaParaNoGuardarUnCodigoQueNadieRecibio()
    {
        _envio.EnviarAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(Result.Fallo(VerificacionErrors.EnvioNoDisponible));

        (await _manejadores.Handle(Emision, default)).Error.Should().Be(VerificacionErrors.EnvioNoDisponible);
    }

    [Fact]
    public async Task Validar_SinCodigoEmitido_RespondeNoSolicitadoComoValor()
    {
        var resultado = await _manejadores.Handle(new ValidarCodigoDeVerificacion(Actor, "ConfirmarDesembolso", "huella-1", "123456"), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.CodigoDeError.Should().Be(VerificacionErrors.CodigoNoSolicitado);
    }

    [Fact]
    public async Task Validar_UnIntentoFallido_EsUnValorParaQueLaTransaccionLoGuarde()
    {
        var (codigo, enClaro) = CodigoDeVerificacion.Emitir(new UsuarioId(Actor), "ConfirmarDesembolso", "huella-1", Ahora).Valor;
        _codigos.UltimoAsync(new UsuarioId(Actor), "ConfirmarDesembolso", "huella-1", Arg.Any<CancellationToken>()).Returns(codigo);
        var incorrecto = enClaro == "000000" ? "000001" : "000000";

        var resultado = await _manejadores.Handle(new ValidarCodigoDeVerificacion(Actor, "ConfirmarDesembolso", "huella-1", incorrecto), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoIncorrecto, 2));
        codigo.IntentosFallidos.Should().Be(1);
    }
}
