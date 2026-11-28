using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Behaviors;

public class BehaviorsTests
{
    // Comando dummy para pruebas de decoradores
    [Ascenso.Programas.Application.Autorizacion.RequiereTipoDeUsuario(Ascenso.Programas.Application.Autorizacion.TiposDeUsuario.Direccion)]
    public sealed record DummyCommand : IRequest<Result>, ICommand;

    // ── 2.5.1 / 2.5.2 / 2.5.3: AutorizacionBehavior ──────────────────────────

    [Fact]
    public async Task AutorizacionBehavior_CA2606_RolDistintoDeDireccion_RetornaAccesoDenegado()
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.Rol.Returns("Coordinador"); // Rol incorrecto
        actual.Tiene2FA.Returns(true);

        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        var behavior = new AutorizacionBehavior<DummyCommand, Result>(actual);

        var resultado = await behavior.Handle(new DummyCommand(), next, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.AccesoDenegado");
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task AutorizacionBehavior_RN12_DireccionSin2FA_RetornaAccesoDenegado()
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.Rol.Returns("Direccion");
        actual.Tiene2FA.Returns(false); // Sin 2FA

        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        var behavior = new AutorizacionBehavior<DummyCommand, Result>(actual);

        var resultado = await behavior.Handle(new DummyCommand(), next, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.AccesoDenegado");
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task AutorizacionBehavior_DireccionCon2FA_EjecutaNext()
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.Rol.Returns("Direccion");
        actual.Tiene2FA.Returns(true);

        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Success());

        var behavior = new AutorizacionBehavior<DummyCommand, Result>(actual);
        var resultado = await behavior.Handle(new DummyCommand(), next, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await next.Received(1).Invoke();
    }

    // ── 2.5.5 / 2.5.6: TransaccionBehavior (RN-03 todo o nada) ───────────────

    [Fact]
    public async Task TransaccionBehavior_RN03_CaminoFeliz_HaceCommitYSavesChanges()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);

        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Success());

        var behavior = new TransaccionBehavior<DummyCommand, Result>(uow);
        var resultado = await behavior.Handle(new DummyCommand(), next, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await tx.DidNotReceive().RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransaccionBehavior_RN03_SiHandlerFalla_HaceRollbackYNoCommit()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);

        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Failure(new Error("Error.Test", "Fallo simulado")));

        var behavior = new TransaccionBehavior<DummyCommand, Result>(uow);
        var resultado = await behavior.Handle(new DummyCommand(), next, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransaccionBehavior_RN03_SiOcurreExcepcion_HaceRollbackYPropaga()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);

        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Task.FromException<Result>(new InvalidOperationException("Falla de conexión a base de datos")));

        var behavior = new TransaccionBehavior<DummyCommand, Result>(uow);

        var act = () => behavior.Handle(new DummyCommand(), next, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    // ── 2.5.4: ValidacionBehavior ─────────────────────────────────────────────

    [Fact]
    public async Task ValidacionBehavior_SiHayErrores_NoEjecutaNextYRetornaFallo()
    {
        var validator = Substitute.For<IValidator<DummyCommand>>();
        validator.ValidateAsync(Arg.Any<ValidationContext<DummyCommand>>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult(new[]
            {
                new ValidationFailure("Campo1", "Error 1"),
                new ValidationFailure("Campo2", "Error 2")
            }));

        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        var behavior = new ValidacionBehavior<DummyCommand, Result>(new[] { validator });

        var resultado = await behavior.Handle(new DummyCommand(), next, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.Error");
        resultado.Error.Descripcion.Should().Contain("Error 1").And.Contain("Error 2");
        await next.DidNotReceive().Invoke();
    }
}
