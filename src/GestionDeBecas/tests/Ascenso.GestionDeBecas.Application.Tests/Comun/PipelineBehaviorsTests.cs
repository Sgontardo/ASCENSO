using Ascenso.GestionDeBecas.Application;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Behaviors;
using Ascenso.GestionDeBecas.Domain.Comun;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests.Comun;

public class PipelineBehaviorsTests
{
    public sealed record ComandoDePrueba(string Nombre, bool FallarEnNegocio = false, bool LanzarExcepcion = false) : IComando;
    public sealed record ComandoConValorDePrueba(int Numero) : IComando<string>;
    public sealed record ConsultaDePrueba(string Filtro) : IConsulta<string>;

    public sealed class ComandoDePruebaValidator : AbstractValidator<ComandoDePrueba>
    {
        public ComandoDePruebaValidator() =>
            RuleFor(x => x.Nombre).NotEmpty().WithMessage("El nombre es obligatorio.");
    }

    public sealed class ConsultaDePruebaValidator : AbstractValidator<ConsultaDePrueba>
    {
        public ConsultaDePruebaValidator() =>
            RuleFor(x => x.Filtro).NotEmpty().WithMessage("El filtro es obligatorio.");
    }

    private sealed class ComandoDePruebaHandler : IRequestHandler<ComandoDePrueba, Result>
    {
        public Task<Result> Handle(ComandoDePrueba request, CancellationToken cancellationToken)
        {
            if (request.LanzarExcepcion)
                throw new InvalidOperationException("Fallo inesperado");

            return Task.FromResult(request.FallarEnNegocio
                ? Result.Fallo(new Error("Negocio.Regla", "No cumple la regla."))
                : Result.Exito());
        }
    }

    private sealed class ConsultaDePruebaHandler : IRequestHandler<ConsultaDePrueba, Result<string>>
    {
        public Task<Result<string>> Handle(ConsultaDePrueba request, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Exito($"ok:{request.Filtro}"));
    }

    [Fact]
    public async Task ValidacionBehavior_bloquea_comando_invalido_sin_invocar_siguiente()
    {
        var behavior = new ValidacionBehavior<ComandoDePrueba, Result>([new ComandoDePruebaValidator()]);
        var siguienteInvocado = false;

        var resultado = await behavior.Handle(
            new ComandoDePrueba(""),
            () =>
            {
                siguienteInvocado = true;
                return Task.FromResult(Result.Exito());
            },
            CancellationToken.None);

        siguienteInvocado.Should().BeFalse();
        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.Datos");
        resultado.Error.Mensaje.Should().Contain("El nombre es obligatorio.");
    }

    [Fact]
    public async Task ValidacionBehavior_devuelve_Result_generico_fallido_en_consulta_invalida()
    {
        var behavior = new ValidacionBehavior<ConsultaDePrueba, Result<string>>([new ConsultaDePruebaValidator()]);

        var resultado = await behavior.Handle(
            new ConsultaDePrueba("   "),
            () => Task.FromResult(Result.Exito("nunca")),
            CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.Datos");
        resultado.Error.Mensaje.Should().Contain("El filtro es obligatorio.");
    }

    [Fact]
    public async Task TransaccionBehavior_confirma_cuando_el_comando_es_exitoso()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ComandoConValorDePrueba, Result<string>>(uow);

        var resultado = await behavior.Handle(
            new ComandoConValorDePrueba(7),
            () => Task.FromResult(Result.Exito("creado")),
            CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be("creado");
        await uow.Received(1).IniciarTransaccionAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransaccionBehavior_revierte_y_no_confirma_cuando_el_comando_devuelve_fallo()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ComandoDePrueba, Result>(uow);

        var resultado = await behavior.Handle(
            new ComandoDePrueba("ok", FallarEnNegocio: true),
            () => Task.FromResult(Result.Fallo(new Error("Prueba.Fallo", "Regla incumplida"))),
            CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        await uow.Received(1).IniciarTransaccionAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransaccionBehavior_revierte_y_propaga_si_ocurre_una_excepcion()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ComandoDePrueba, Result>(uow);

        var ejecutar = () => behavior.Handle(
            new ComandoDePrueba("ok", LanzarExcepcion: true),
            () => throw new InvalidOperationException("Error de infraestructura"),
            CancellationToken.None);

        await ejecutar.Should().ThrowAsync<InvalidOperationException>();
        await uow.Received(1).IniciarTransaccionAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransaccionBehavior_no_abre_transaccion_en_consultas()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var behavior = new TransaccionBehavior<ConsultaDePrueba, Result<string>>(uow);

        var resultado = await behavior.Handle(
            new ConsultaDePrueba("activas"),
            () => Task.FromResult(Result.Exito("ok")),
            CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await uow.DidNotReceive().IniciarTransaccionAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().RevertirAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistroTecnicoBehavior_ejecuta_y_propaga_excepciones()
    {
        var logger = Substitute.For<ILogger<RegistroTecnicoBehavior<ComandoDePrueba, Result>>>();
        var behavior = new RegistroTecnicoBehavior<ComandoDePrueba, Result>(logger);

        var exito = await behavior.Handle(
            new ComandoDePrueba("ok"),
            () => Task.FromResult(Result.Exito()),
            CancellationToken.None);
        exito.EsExito.Should().BeTrue();

        var fallo = () => behavior.Handle(
            new ComandoDePrueba("boom"),
            () => throw new InvalidOperationException("boom"),
            CancellationToken.None);
        await fallo.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Pipeline_completo_valida_antes_de_abrir_transaccion_y_confirma_en_exito()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(uow);
        services.AddGestionDeBecasApplication();
        services.AddTransient<IValidator<ComandoDePrueba>, ComandoDePruebaValidator>();
        services.AddTransient<IValidator<ConsultaDePrueba>, ConsultaDePruebaValidator>();
        services.AddTransient<IRequestHandler<ComandoDePrueba, Result>, ComandoDePruebaHandler>();
        services.AddTransient<IRequestHandler<ConsultaDePrueba, Result<string>>, ConsultaDePruebaHandler>();

        await using var provider = services.BuildServiceProvider();
        var sender = provider.GetRequiredService<ISender>();

        // 1) Comando inválido: ValidacionBehavior corta antes de abrir transacción
        var invalido = await sender.Send(new ComandoDePrueba(""));
        invalido.EsFallo.Should().BeTrue();
        await uow.DidNotReceive().IniciarTransaccionAsync(Arg.Any<CancellationToken>());

        // 2) Comando válido: abre y confirma transacción
        var valido = await sender.Send(new ComandoDePrueba("válido"));
        valido.EsExito.Should().BeTrue();
        await uow.Received(1).IniciarTransaccionAsync(Arg.Any<CancellationToken>());
        await uow.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());

        // 3) Consulta válida: no abre transacción
        uow.ClearReceivedCalls();
        var consulta = await sender.Send(new ConsultaDePrueba("becas"));
        consulta.EsExito.Should().BeTrue();
        consulta.Valor.Should().Be("ok:becas");
        await uow.DidNotReceive().IniciarTransaccionAsync(Arg.Any<CancellationToken>());
    }
}
