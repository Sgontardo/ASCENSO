using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comportamientos;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Evaluacion.Application.Tests.Comportamientos;

public class AlcanceDelProgramaBehaviorTests
{
    [Fact]
    public async Task CA_14_5_ProgramaFueraDelAlcance_DevuelveAccesoDenegado_SinEjecutarElHandler()
    {
        var usuario = UsuarioDePrueba.CoordinadorDe(ProgramaId.Nuevo());
        var behavior = new AlcanceDelProgramaBehavior<ComandoDePrueba, Result<int>>(usuario);
        var ejecutado = false;

        var resultado = await behavior.Handle(new ComandoDePrueba(Guid.NewGuid()), () =>
        {
            ejecutado = true;
            return Task.FromResult<Result<int>>(1);
        }, CancellationToken.None);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        ejecutado.Should().BeFalse();
    }

    [Fact]
    public async Task ProgramaACargo_EjecutaElHandler()
    {
        var programa = ProgramaId.Nuevo();
        var behavior = new AlcanceDelProgramaBehavior<ComandoDePrueba, Result<int>>(UsuarioDePrueba.CoordinadorDe(programa));

        var resultado = await behavior.Handle(new ComandoDePrueba(programa.Valor),
            () => Task.FromResult<Result<int>>(7), CancellationToken.None);

        resultado.Valor.Should().Be(7);
    }

    [Fact]
    public async Task RequestSinPrograma_NoSeVerifica()
    {
        var behavior = new AlcanceDelProgramaBehavior<ConsultaDePrueba, Result>(new UsuarioDePrueba());

        var resultado = await behavior.Handle(new ConsultaDePrueba(),
            () => Task.FromResult(Result.Exito()), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
    }
}

public class ValidacionBehaviorTests
{
    private sealed class ValidadorDePrueba : AbstractValidator<ComandoDePrueba>
    {
        public ValidadorDePrueba() => RuleFor(c => c.Dato).NotEmpty().WithMessage("El dato es obligatorio.");
    }

    [Fact]
    public async Task DatosInvalidos_DevuelveErrorDeValidacion_SinEjecutarElHandler()
    {
        var behavior = new ValidacionBehavior<ComandoDePrueba, Result<int>>(new[] { new ValidadorDePrueba() });
        var ejecutado = false;

        var resultado = await behavior.Handle(new ComandoDePrueba(Guid.NewGuid(), Dato: ""), () =>
        {
            ejecutado = true;
            return Task.FromResult<Result<int>>(1);
        }, CancellationToken.None);

        resultado.Error.Codigo.Should().StartWith("Validacion.");
        resultado.Error.Descripcion.Should().Contain("El dato es obligatorio.");
        ejecutado.Should().BeFalse();
    }

    [Fact]
    public async Task DatosValidos_EjecutaElHandler()
    {
        var behavior = new ValidacionBehavior<ComandoDePrueba, Result<int>>(new[] { new ValidadorDePrueba() });

        var resultado = await behavior.Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(3), CancellationToken.None);

        resultado.Valor.Should().Be(3);
    }
}

public class TransaccionBehaviorTests
{
    private readonly IUnidadDeTrabajo _unidad = Substitute.For<IUnidadDeTrabajo>();
    private readonly ITransaccion _transaccion = Substitute.For<ITransaccion>();

    public TransaccionBehaviorTests() =>
        _unidad.IniciarTransaccionAsync(Arg.Any<CancellationToken>()).Returns(_transaccion);

    private TransaccionBehavior<ComandoDePrueba, Result<int>> Behavior() => new(_unidad);

    [Fact]
    public async Task ComandoExitoso_ConfirmaLaUnidadDeTrabajo_YCompletaLaTransaccion()
    {
        var resultado = await Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        Received.InOrder(() =>
        {
            _unidad.ConfirmarAsync(Arg.Any<CancellationToken>());
            _transaccion.CompletarAsync(Arg.Any<CancellationToken>());
        });
        await _transaccion.DidNotReceive().RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ComandoFallido_RevierteSinConfirmar()
    {
        var error = new Error("Prueba.Fallo", "fallo");

        var resultado = await Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(error), CancellationToken.None);

        resultado.Error.Should().Be(error);
        await _unidad.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
        await _transaccion.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExcepcionEnElHandler_RevierteYPropaga()
    {
        var accion = () => Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => throw new InvalidOperationException("falla"), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await _unidad.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
        await _transaccion.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FallaAlConfirmar_BitacoraIncluida_RevierteYPropaga()
    {
        _unidad.ConfirmarAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("bitácora"));

        var accion = () => Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await _transaccion.DidNotReceive().CompletarAsync(Arg.Any<CancellationToken>());
        await _transaccion.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConflictoDeConcurrencia_DevuelveErrorDeConcurrencia()
    {
        _unidad.ConfirmarAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ConflictoDeConcurrenciaException());

        var resultado = await Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        resultado.Error.Should().Be(Error.ConflictoDeConcurrencia);
        await _transaccion.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consulta_NoAbreTransaccion()
    {
        var behavior = new TransaccionBehavior<ConsultaDePrueba, Result>(_unidad);

        await behavior.Handle(new ConsultaDePrueba(), () => Task.FromResult(Result.Exito()), CancellationToken.None);

        await _unidad.DidNotReceive().IniciarTransaccionAsync(Arg.Any<CancellationToken>());
    }
}

public class RegistroTecnicoBehaviorTests
{
    private readonly LoggerEnMemoria<RegistroTecnicoBehavior<ComandoDePrueba, Result<int>>> _logger = new();

    private RegistroTecnicoBehavior<ComandoDePrueba, Result<int>> Behavior() =>
        new(_logger, new UsuarioDePrueba(), new CorrelacionFija());

    [Fact]
    public async Task ComandoExitoso_RegistraUnaEntrada_ConCorrelacionComandoYResultado()
    {
        await Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(1), CancellationToken.None);

        _logger.Entradas.Should().ContainSingle().Which.Mensaje.Should()
            .Contain("corr-prueba").And.Contain(nameof(ComandoDePrueba)).And.Contain("Exito");
    }

    [Fact]
    public async Task ComandoFallido_TambienRegistraUnaEntrada_ConElCodigoDeError()
    {
        await Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => Task.FromResult<Result<int>>(new Error("Prueba.Fallo", "x")), CancellationToken.None);

        _logger.Entradas.Should().ContainSingle().Which.Mensaje.Should().Contain("Prueba.Fallo");
    }

    [Fact]
    public async Task Excepcion_RegistraUnaEntradaDeError_YPropaga()
    {
        var accion = () => Behavior().Handle(new ComandoDePrueba(Guid.NewGuid()),
            () => throw new InvalidOperationException("falla"), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        _logger.Entradas.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Error);
    }
}
