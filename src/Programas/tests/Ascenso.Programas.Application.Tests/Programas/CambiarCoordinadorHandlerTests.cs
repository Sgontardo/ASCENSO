using Ascenso.Programas.Domain.Programas.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Programas;

/// <summary>
/// Pruebas para CambiarCoordinadorHandler (2.4.2, FA-6).
/// </summary>
public class CambiarCoordinadorHandlerTests
{
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IUsuarioReader _usuarios = Substitute.For<IUsuarioReader>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly INotificador _notificador = Substitute.For<INotificador>();

    private readonly CambiarCoordinadorHandler _handler;
    private readonly DateTimeOffset _ahora = DateTimeOffset.UtcNow;
    private readonly Guid _coordinadorAnteriorId = Guid.NewGuid();
    private readonly Guid _coordinadorNuevoId = Guid.NewGuid();

    public CambiarCoordinadorHandlerTests()
    {
        _reloj.Ahora.Returns(_ahora);
        _actual.UsuarioId.Returns(Guid.NewGuid());
        _actual.Rol.Returns("Direccion");

        _usuarios.EsCoordinadorAsync(_coordinadorNuevoId, Arg.Any<CancellationToken>()).Returns(true);

        _handler = new CambiarCoordinadorHandler(
            _programas, _usuarios, _actual, _reloj, _notificador, _publisher);
    }

    private ProgramaDeBeca CrearPrograma() =>
        ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Liderazgo").Valor,
            null,
            Guid.NewGuid(),
            Cobertura.Total(),
            Cupo.Crear(5).Valor,
            DuracionEnPeriodos.Crear(2).Valor,
            false,
            false,
            _coordinadorAnteriorId,
            new[] { new NuevoAporte(Guid.NewGuid(), Dinero.Crear(10000m).Valor) },
            _ahora).Valor;

    [Fact]
    public async Task Handle_FA6_CambiarCoordinador_NuevoQuedaAsignadoYSeNotifica()
    {
        var programa = CrearPrograma();
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);

        var cmd = new CambiarCoordinadorCommand(
            programa.Id,
            _coordinadorNuevoId,
            "Reasignación de responsabilidades por cambio de departamento.");

        var res = await _handler.Handle(cmd, CancellationToken.None);

        res.EsExito.Should().BeTrue();
        programa.CoordinadorId.Should().Be(_coordinadorNuevoId);

        await _publisher.Received(1).Publish(
            Arg.Is<object>(e => e is DomainEventNotification<CoordinadorDeProgramaAsignado> &&
                ((DomainEventNotification<CoordinadorDeProgramaAsignado>)e).Justificacion == cmd.Justificacion &&
                ((DomainEventNotification<CoordinadorDeProgramaAsignado>)e).DomainEvent.CoordinadorAnteriorId == _coordinadorAnteriorId &&
                ((DomainEventNotification<CoordinadorDeProgramaAsignado>)e).DomainEvent.CoordinadorNuevoId == _coordinadorNuevoId),
            Arg.Any<CancellationToken>());

        // Se notifica al nuevo coordinador
        await _notificador.Received(1).NotificarCoordinadorAsync(
            _coordinadorNuevoId,
            "Beca Liderazgo",
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UsuarioNoTieneRolCoordinador_FallaYNoCambia()
    {
        _usuarios.EsCoordinadorAsync(_coordinadorNuevoId, Arg.Any<CancellationToken>()).Returns(false);

        var cmd = new CambiarCoordinadorCommand(Guid.NewGuid(), _coordinadorNuevoId, "Cambio");
        var res = await _handler.Handle(cmd, CancellationToken.None);

        res.EsFallo.Should().BeTrue();
        res.Error.Codigo.Should().Be("Programa.CoordinadorInvalido");

        await _programas.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MismoCoordinador_NoGeneraEntradaEnBitacoraNiNotificacion()
    {
        var programa = CrearPrograma();
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        _usuarios.EsCoordinadorAsync(_coordinadorAnteriorId, Arg.Any<CancellationToken>()).Returns(true);

        var cmd = new CambiarCoordinadorCommand(programa.Id, _coordinadorAnteriorId, "Mismo");
        var res = await _handler.Handle(cmd, CancellationToken.None);

        res.EsExito.Should().BeTrue();
        await _publisher.DidNotReceive().Publish(Arg.Any<object>(), Arg.Any<CancellationToken>());
        await _notificador.DidNotReceive().NotificarCoordinadorAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Reasignacion_PublicaEventoConActor()
    {
        var programa = CrearPrograma();
        programa.LimpiarEventos();
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);

        var r = await _handler.Handle(new CambiarCoordinadorCommand(programa.Id, _coordinadorNuevoId,
            "Reasignación de responsabilidades."), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await _publisher.Received(1).Publish(
            Arg.Is<object>(e => e is DomainEventNotification<CoordinadorDeProgramaAsignado> &&
                ((DomainEventNotification<CoordinadorDeProgramaAsignado>)e).ActorId == _actual.UsuarioId),
            Arg.Any<CancellationToken>());
    }
}
