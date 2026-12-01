using Ascenso.Programas.Application.Programas.Revisar;
using Ascenso.Programas.Domain.Programas.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Events;

/// <summary>
/// HU-28 tareas 3.4 y 3.6: bitácora y aviso al Coordinador de ProgramaDeBecaAprobado / ProgramaDeBecaDevuelto,
/// y traducción del conflicto de concurrencia en TransaccionBehavior.
/// </summary>
public class EventosDeRevisionTests
{
    private readonly IBitacora _bitacora = Substitute.For<IBitacora>();
    private readonly INotificador _notificador = Substitute.For<INotificador>();
    private readonly DateTimeOffset _ahora = new(2026, 11, 25, 9, 0, 0, TimeSpan.Zero);
    private readonly Guid _direccion = Guid.NewGuid();
    private readonly Guid _coordinador = Guid.NewGuid();
    private readonly ProgramaDeBeca _programa;
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();

    public EventosDeRevisionTests()
    {
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, _coordinador,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], _ahora).Valor;
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
    }

    private DomainEventNotification<ProgramaDeBecaAprobado> Aprobado(string justificacion = "Aprobado sin observaciones")
        => new(new ProgramaDeBecaAprobado(_programa.Id, _direccion, _coordinador, 7, null, _ahora), _direccion, "Direccion", justificacion);

    private DomainEventNotification<ProgramaDeBecaDevuelto> Devuelto()
        => new(new ProgramaDeBecaDevuelto(_programa.Id, _direccion, _coordinador, 7, "Falta la carrera de Derecho", _ahora),
            _direccion, "Direccion", "Falta la carrera de Derecho");

    // ── Bitácora (RN-03) ──────────────────────────────────────────────────────

    [Fact]
    public async Task Aprobado_EntradaDeBitacoraConVersionEstadosYJustificacion()
    {
        await new ProgramaDeBecaAprobadoBitacoraHandler(_bitacora).Handle(Aprobado(), CancellationToken.None);

        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b =>
                b.Evento == nameof(ProgramaDeBecaAprobado) &&
                b.ActorId == _direccion &&
                b.ActorRol == "Direccion" &&
                b.FechaHora == _ahora &&
                b.AgregadoId == _programa.Id &&
                b.Justificacion == "Aprobado sin observaciones" &&
                Datos(b).Contains("\"VersionRevisada\":7") &&
                Datos(b).Contains("\"EstadoAnterior\":\"PendienteDeAprobacion\"") &&
                Datos(b).Contains("\"EstadoNuevo\":\"Vigente\"")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Devuelto_EntradaDeBitacoraConLasObservacionesComoJustificacion()
    {
        await new ProgramaDeBecaDevueltoBitacoraHandler(_bitacora).Handle(Devuelto(), CancellationToken.None);

        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b =>
                b.Evento == nameof(ProgramaDeBecaDevuelto) &&
                b.Justificacion == "Falta la carrera de Derecho" &&
                Datos(b).Contains("\"EstadoNuevo\":\"EnConfiguracion\"")),
            Arg.Any<CancellationToken>());
    }

    private static string Datos(BitacoraEntry b) => System.Text.Json.JsonSerializer.Serialize(b.Datos);

    // ── Aviso al Coordinador (fuera de la decisión) ───────────────────────────

    [Fact]
    public async Task Aprobado_CA281_AvisaAlCoordinadorQueYaPuedePublicarConvocatorias()
    {
        await new ProgramaDeBecaAprobadoNotificacionHandler(_programas, _notificador).Handle(Aprobado(), CancellationToken.None);

        await _notificador.Received(1).NotificarCoordinadorAsync(
            _coordinador, "Beca Excelencia", Arg.Is<string>(a => a.Contains("convocatorias")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Devuelto_CA282_ElCoordinadorRecibeLasObservaciones()
    {
        await new ProgramaDeBecaDevueltoNotificacionHandler(_programas, _notificador).Handle(Devuelto(), CancellationToken.None);

        await _notificador.Received(1).NotificarCoordinadorAsync(
            _coordinador, "Beca Excelencia", Arg.Is<string>(a => a.Contains("Falta la carrera de Derecho")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FallaDelAviso_NoSePropagaYLaDecisionSeMantiene()
    {
        _notificador.NotificarCoordinadorAsync(default, default!, default!, default)
            .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("SMTP caído")));

        var aprobado = () => new ProgramaDeBecaAprobadoNotificacionHandler(_programas, _notificador).Handle(Aprobado(), CancellationToken.None);
        var devuelto = () => new ProgramaDeBecaDevueltoNotificacionHandler(_programas, _notificador).Handle(Devuelto(), CancellationToken.None);

        await aprobado.Should().NotThrowAsync();
        await devuelto.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Aviso_ProgramaQueYaNoExiste_AvisaSinNombre()
    {
        var repo = Substitute.For<IProgramaRepository>();

        await new ProgramaDeBecaAprobadoNotificacionHandler(repo, _notificador).Handle(Aprobado(), CancellationToken.None);

        await _notificador.Received(1).NotificarCoordinadorAsync(_coordinador, string.Empty, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AvisoDeDevolucion_ProgramaQueYaNoExiste_AvisaSinNombre()
    {
        var repo = Substitute.For<IProgramaRepository>();

        await new ProgramaDeBecaDevueltoNotificacionHandler(repo, _notificador).Handle(Devuelto(), CancellationToken.None);

        await _notificador.Received(1).NotificarCoordinadorAsync(_coordinador, string.Empty, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // ── Conflicto de concurrencia (decisiones simultáneas) ────────────────────

    [Fact]
    public async Task TransaccionBehavior_ConflictoDeConcurrencia_RevierteYDevuelveConcurrenciaConflicto()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new ConflictoDeConcurrenciaException("Otra decisión se aplicó primero.")));
        var next = Substitute.For<RequestHandlerDelegate<Result>>();
        next.Invoke().Returns(Result.Success());
        var behavior = new TransaccionBehavior<AprobarProgramaCommand, Result>(uow);

        var r = await behavior.Handle(new AprobarProgramaCommand(_programa.Id, 7, null), next, CancellationToken.None);

        r.Error.Should().Be(ConflictoDeConcurrenciaException.Conflicto);
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransaccionBehavior_ConflictoEnRespuestaGenerica_DevuelveResultTipado()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<ITransaction>());
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(new ConflictoDeConcurrenciaException("x")));
        var next = Substitute.For<RequestHandlerDelegate<Result<ProgramaRegistradoDto>>>();
        next.Invoke().Returns(Result.Success<ProgramaRegistradoDto>(null!));
        var behavior = new TransaccionBehavior<RegistrarProgramaCommand, Result<ProgramaRegistradoDto>>(uow);

        var r = await behavior.Handle(
            new RegistrarProgramaCommand("Beca", null, Guid.NewGuid(), new CoberturaDto(TipoCobertura.Total), 1, 1, false, false, Guid.NewGuid(), []),
            next, CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Concurrencia.Conflicto");
    }
}
