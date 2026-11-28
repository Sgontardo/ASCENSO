using Ascenso.Programas.Application.Programas.Revisar;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Domain.Programas.Events;
using MediatR;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;
using static Ascenso.Programas.Application.Tests.Programas.Revisar.RevisarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Revisar;

/// <summary>
/// HU-28 tarea 3.1: aprobar (CA-28.1) y devolver (CA-28.2, CA-28.3 / FA-1, FA-2) con la versión revisada.
/// </summary>
public class DecisionesDeLaDireccionTests
{
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();

    private AprobarProgramaHandler Aprobar(ProgramaDeBeca programa)
        => new(RepositorioCon(programa), Direccion(), RelojDespues(), _publisher);

    private DevolverProgramaHandler Devolver(ProgramaDeBeca programa)
        => new(RepositorioCon(programa), Direccion(), RelojDespues(), _publisher);

    // ── Aprobar ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Aprobar_CA281_PendienteQuedaVigenteYPublicaProgramaDeBecaAprobado()
    {
        var programa = await ProgramaPendienteAsync();
        var version = programa.VersionDeRevision;

        var r = await Aprobar(programa).Handle(new AprobarProgramaCommand(programa.Id, version, "Todo en orden"), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.Vigente);
        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<ProgramaDeBecaAprobado>(o, n =>
                n.DomainEvent.ProgramaId == programa.Id &&
                n.DomainEvent.VersionRevisada == version &&
                n.DomainEvent.DecisorId == DireccionId &&
                n.ActorId == DireccionId &&
                n.ActorRol == "Direccion" &&
                n.Justificacion == "Todo en orden")),
            Arg.Any<CancellationToken>());
        programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public async Task Aprobar_SinComentario_UsaJustificacionEstandar()
    {
        var programa = await ProgramaPendienteAsync();

        await Aprobar(programa).Handle(new AprobarProgramaCommand(programa.Id, programa.VersionDeRevision, null), CancellationToken.None);

        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<ProgramaDeBecaAprobado>(o, n => n.Justificacion.Contains("Aprobación"))),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Aprobar_VersionDesactualizada_EsFalloSinPublicar()
    {
        var programa = await ProgramaPendienteAsync();

        var r = await Aprobar(programa).Handle(new AprobarProgramaCommand(programa.Id, programa.VersionDeRevision - 1, null), CancellationToken.None);

        r.Error.Codigo.Should().Be(RevisionErrors.CodigoVersionDesactualizada);
        programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default!, default);
    }

    [Fact]
    public async Task Aprobar_ProgramaEnConfiguracion_EsFalloNoEstaPendiente()
    {
        var programa = Programa();

        var r = await Aprobar(programa).Handle(new AprobarProgramaCommand(programa.Id, programa.VersionDeRevision, null), CancellationToken.None);

        r.Error.Codigo.Should().Be(RevisionErrors.CodigoNoEstaPendiente);
    }

    [Fact]
    public async Task Aprobar_ProgramaInexistente_NoEncontrado()
    {
        var r = await new AprobarProgramaHandler(RepositorioCon(), Direccion(), RelojDespues(), _publisher)
            .Handle(new AprobarProgramaCommand(Guid.NewGuid(), 1, null), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    [Fact]
    public async Task Aprobar_RN03_FallaDeLaBitacora_RevierteYNoConfirma()
    {
        // Los manejadores de bitácora corren dentro de la publicación; si fallan, TransaccionBehavior revierte todo.
        var programa = await ProgramaPendienteAsync();
        _publisher.Publish(default!, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("BD caída")));
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);
        var cmd = new AprobarProgramaCommand(programa.Id, programa.VersionDeRevision, null);

        var accion = () => new TransaccionBehavior<AprobarProgramaCommand, Result>(uow)
            .Handle(cmd, () => Aprobar(programa).Handle(cmd, CancellationToken.None), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Devolver ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Devolver_CA282_FA1_QuedaEnConfiguracionYPublicaConLasObservacionesComoJustificacion()
    {
        var programa = await ProgramaPendienteAsync();

        var r = await Devolver(programa).Handle(
            new DevolverProgramaCommand(programa.Id, programa.VersionDeRevision, "Falta la carrera de Derecho"), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        programa.UltimasObservaciones!.Valor.Should().Be("Falta la carrera de Derecho");
        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<ProgramaDeBecaDevuelto>(o, n =>
                n.DomainEvent.Observaciones == "Falta la carrera de Derecho" &&
                n.Justificacion == "Falta la carrera de Derecho")),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public async Task Devolver_CA283_FA2_SinObservaciones_NoSeRegistraYSiguePendiente(string? observaciones)
    {
        var programa = await ProgramaPendienteAsync();

        var r = await Devolver(programa).Handle(
            new DevolverProgramaCommand(programa.Id, programa.VersionDeRevision, observaciones), CancellationToken.None);

        r.Error.Should().Be(RevisionErrors.ObservacionesRequeridas);
        programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
        programa.HistorialDeRevisiones.Should().BeEmpty();
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default!, default);
    }

    [Fact]
    public async Task Devolver_ObservacionesDeMasDe2000_EsFallo()
    {
        var programa = await ProgramaPendienteAsync();

        var r = await Devolver(programa).Handle(
            new DevolverProgramaCommand(programa.Id, programa.VersionDeRevision, new string('a', 2_001)), CancellationToken.None);

        r.Error.Should().Be(RevisionErrors.ObservacionesDemasiadoLargas);
    }

    [Fact]
    public async Task Devolver_ProgramaYaAprobado_EsFalloEInformaVigente()
    {
        var programa = await ProgramaPendienteAsync();
        programa.Aprobar(DireccionId, programa.VersionDeRevision, null, Despues);
        programa.LimpiarEventos();

        var r = await Devolver(programa).Handle(
            new DevolverProgramaCommand(programa.Id, programa.VersionDeRevision, "Tarde"), CancellationToken.None);

        r.Error.Codigo.Should().Be(RevisionErrors.CodigoNoEstaPendiente);
        r.Error.Descripcion.Should().Contain("Vigente");
    }

    [Fact]
    public async Task Devolver_VersionDesactualizada_EsFallo()
    {
        var programa = await ProgramaPendienteAsync();

        var r = await Devolver(programa).Handle(
            new DevolverProgramaCommand(programa.Id, programa.VersionDeRevision + 5, "Falta Derecho"), CancellationToken.None);

        r.Error.Codigo.Should().Be(RevisionErrors.CodigoVersionDesactualizada);
    }

    [Fact]
    public async Task Devolver_ProgramaInexistente_NoEncontrado()
    {
        var r = await new DevolverProgramaHandler(RepositorioCon(), Direccion(), RelojDespues(), _publisher)
            .Handle(new DevolverProgramaCommand(Guid.NewGuid(), 1, "Falta Derecho"), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    // ── Validadores (formato) ─────────────────────────────────────────────────

    [Fact]
    public void ValidadorAprobar_ProgramaVacioVersionCeroYComentarioLargo_TresErrores()
    {
        var errores = new AprobarProgramaValidator().Validate(new AprobarProgramaCommand(Guid.Empty, 0, new string('x', 2_001))).Errors;

        errores.Select(e => e.PropertyName).Should().BeEquivalentTo(
            [nameof(AprobarProgramaCommand.ProgramaId), nameof(AprobarProgramaCommand.VersionRevisada), nameof(AprobarProgramaCommand.Comentario)]);
    }

    [Fact]
    public void ValidadorAprobar_Valido()
    {
        new AprobarProgramaValidator().Validate(new AprobarProgramaCommand(Guid.NewGuid(), 3, null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void ValidadorDevolver_ProgramaVacioYVersionNegativa_SonInvalidos()
    {
        var errores = new DevolverProgramaValidator().Validate(new DevolverProgramaCommand(Guid.Empty, -1, "x")).Errors;

        errores.Select(e => e.PropertyName).Should().BeEquivalentTo(
            [nameof(DevolverProgramaCommand.ProgramaId), nameof(DevolverProgramaCommand.VersionRevisada)]);
    }

    [Fact]
    public void ValidadorDevolver_NoValidaLasObservaciones_LasValidaElDominioConSuCodigo()
    {
        // CA-28.3: el error de observaciones debe llegar con su código propio (Revision.ObservacionesRequeridas)
        new DevolverProgramaValidator().Validate(new DevolverProgramaCommand(Guid.NewGuid(), 1, null)).IsValid.Should().BeTrue();
    }
}
