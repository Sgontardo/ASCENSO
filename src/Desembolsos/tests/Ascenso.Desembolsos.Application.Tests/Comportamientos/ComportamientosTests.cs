using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Comportamientos;
using Ascenso.Desembolsos.Domain.Comun;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Comportamientos;

public class ComportamientosTests
{
    public sealed record ComandoPrueba(string Texto) : IComando<string>;
    public sealed record ComandoSinValor(string Texto) : IComando;

    private sealed class ValidadorPrueba : AbstractValidator<ComandoPrueba>
    {
        public ValidadorPrueba() => RuleFor(x => x.Texto).NotEmpty().WithMessage("Texto obligatorio.");
    }

    private static IUsuarioActual Usuario()
    {
        var u = Substitute.For<IUsuarioActual>();
        u.UsuarioId.Returns(UsuarioId.Nuevo());
        u.Rol.Returns("Becario");
        return u;
    }

    // ---------- ValidacionBehavior ----------

    [Fact]
    public async Task Validacion_con_errores_corta_y_no_llama_al_handler()
    {
        var behavior = new ValidacionBehavior<ComandoPrueba, Result<string>>(new[] { new ValidadorPrueba() });
        var handlerLlamado = false;

        var r = await behavior.Handle(new ComandoPrueba(""), () =>
        {
            handlerLlamado = true;
            return Task.FromResult(Result.Exito("ok"));
        }, CancellationToken.None);

        handlerLlamado.Should().BeFalse();
        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Validacion.Datos");
        r.Error.Mensaje.Should().Contain("Texto obligatorio.");
    }

    [Fact]
    public async Task Validacion_sin_errores_continua_al_handler()
    {
        var behavior = new ValidacionBehavior<ComandoPrueba, Result<string>>(new[] { new ValidadorPrueba() });

        var r = await behavior.Handle(new ComandoPrueba("hola"),
            () => Task.FromResult(Result.Exito("ok")), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be("ok");
    }

    [Fact]
    public async Task Validacion_funciona_tambien_con_Result_sin_valor()
    {
        var validador = new InlineValidator<ComandoSinValor>();
        validador.RuleFor(x => x.Texto).NotEmpty().WithMessage("Falta texto.");
        var behavior = new ValidacionBehavior<ComandoSinValor, Result>(new[] { validador });

        var r = await behavior.Handle(new ComandoSinValor(""),
            () => Task.FromResult(Result.Exito()), CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Validacion.Datos");
    }

    // ---------- TransaccionBehavior ----------

    [Fact]
    public async Task Transaccion_confirma_solo_si_el_resultado_es_exito()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ComandoPrueba, Result<string>>(uow);

        var r = await behavior.Handle(new ComandoPrueba("x"),
            () => Task.FromResult(Result.Exito("ok")), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await uow.Received(1).IniciarTransaccionAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transaccion_revierte_si_el_resultado_es_fallo()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ComandoPrueba, Result<string>>(uow);

        var r = await behavior.Handle(new ComandoPrueba("x"),
            () => Task.FromResult(Result.Fallo<string>(Error.AccesoDenegado)), CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        await uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transaccion_revierte_y_relanza_si_el_handler_lanza_excepcion()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ComandoPrueba, Result<string>>(uow);

        var accion = () => behavior.Handle(new ComandoPrueba("x"),
            () => throw new InvalidOperationException("boom"), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transaccion_revierte_si_ConfirmarAsync_falla()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        uow.ConfirmarAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("bitácora")));
        var behavior = new TransaccionBehavior<ComandoPrueba, Result<string>>(uow);

        var accion = () => behavior.Handle(new ComandoPrueba("x"),
            () => Task.FromResult(Result.Exito("ok")), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transaccion_convierte_ErrorDeNegocioException_al_guardar_en_fallo_y_revierte()
    {
        var error = new Error("DatosDePago.YaRegistrados", "Ya existen datos.");
        var uow = Substitute.For<IUnidadDeTrabajo>();
        uow.ConfirmarAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new ErrorDeNegocioException(error)));
        var behavior = new TransaccionBehavior<ComandoPrueba, Result<string>>(uow);

        var r = await behavior.Handle(new ComandoPrueba("x"),
            () => Task.FromResult(Result.Exito("ok")), CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(error);
        await uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transaccion_convierte_ErrorDeNegocioException_del_handler_en_fallo()
    {
        var error = Error.Conflicto("choque");
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ComandoPrueba, Result<string>>(uow);

        var r = await behavior.Handle(new ComandoPrueba("x"),
            () => throw new ErrorDeNegocioException(error), CancellationToken.None);

        r.Error.Should().Be(error);
        await uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
    }

    // ---------- RegistroTecnicoBehavior ----------

    [Fact]
    public async Task RegistroTecnico_devuelve_el_resultado_sin_alterarlo()
    {
        var behavior = new RegistroTecnicoBehavior<ComandoPrueba, Result<string>>(
            NullLogger<RegistroTecnicoBehavior<ComandoPrueba, Result<string>>>.Instance, Usuario());

        var r = await behavior.Handle(new ComandoPrueba("secreto"),
            () => Task.FromResult(Result.Exito("ok")), CancellationToken.None);

        r.Valor.Should().Be("ok");
    }

    [Fact]
    public async Task RegistroTecnico_relanza_las_excepciones()
    {
        var behavior = new RegistroTecnicoBehavior<ComandoPrueba, Result<string>>(
            NullLogger<RegistroTecnicoBehavior<ComandoPrueba, Result<string>>>.Instance, Usuario());

        var accion = () => behavior.Handle(new ComandoPrueba("x"),
            () => throw new InvalidOperationException("boom"), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }
}
