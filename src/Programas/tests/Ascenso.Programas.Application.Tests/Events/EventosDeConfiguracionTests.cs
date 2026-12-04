using Ascenso.Programas.Domain.Programas.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Events;

/// <summary>
/// HU-27: los eventos ConfiguracionDeProgramaGuardada y ConfiguracionDeProgramaEnviada llegan a la bitácora
/// inmutable (RN-03) y el envío avisa a la Dirección (CA-27.1), sin que una falla del aviso revierta el envío.
/// </summary>
public class EventosDeConfiguracionTests
{
    private readonly IBitacora _bitacora = Substitute.For<IBitacora>();
    private readonly DateTimeOffset _ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _actorId = Guid.NewGuid();
    private readonly Guid _programaId = Guid.NewGuid();

    [Fact]
    public async Task Guardada_GeneraEntradaDeBitacoraConApartados()
    {
        var handler = new ConfiguracionDeProgramaGuardadaBitacoraHandler(_bitacora);
        var evento = new ConfiguracionDeProgramaGuardada(_programaId, _actorId, ["Universidades", "Plazos"], _ahora);

        await handler.Handle(new DomainEventNotification<ConfiguracionDeProgramaGuardada>(
            evento, _actorId, "Coordinador", "Guardado"), CancellationToken.None);

        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b =>
                b.Evento == nameof(ConfiguracionDeProgramaGuardada) &&
                b.ActorId == _actorId &&
                b.ActorRol == "Coordinador" &&
                b.FechaHora == _ahora &&
                b.AgregadoId == _programaId &&
                b.Justificacion == "Guardado" &&
                b.Datos != null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enviada_GeneraEntradaDeBitacora()
    {
        var handler = new ConfiguracionDeProgramaEnviadaBitacoraHandler(_bitacora);
        var evento = new ConfiguracionDeProgramaEnviada(_programaId, _actorId, _ahora);

        await handler.Handle(new DomainEventNotification<ConfiguracionDeProgramaEnviada>(
            evento, _actorId, "Coordinador", "Envío"), CancellationToken.None);

        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b =>
                b.Evento == nameof(ConfiguracionDeProgramaEnviada) &&
                b.AgregadoId == _programaId &&
                b.FechaHora == _ahora),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enviada_CA271_AvisaALaDireccionConElNombreDelPrograma()
    {
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], _ahora).Valor;
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var notificador = Substitute.For<INotificador>();
        var handler = new ConfiguracionDeProgramaEnviadaNotificacionHandler(repo, notificador);

        await handler.Handle(new DomainEventNotification<ConfiguracionDeProgramaEnviada>(
            new ConfiguracionDeProgramaEnviada(programa.Id, _actorId, _ahora), _actorId, "Coordinador", "Envío"),
            CancellationToken.None);

        await notificador.Received(1).NotificarDireccionAsync(
            programa.Id, "Beca Excelencia", Arg.Is<string>(a => a.Contains("aprob")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enviada_FallaDelAviso_NoSePropaga()
    {
        // El aviso no forma parte de la decisión: si falla, el envío no se revierte (se reintenta en el adaptador).
        var repo = Substitute.For<IProgramaRepository>();
        repo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);
        var notificador = Substitute.For<INotificador>();
        notificador.NotificarDireccionAsync(default, default!, default!, default)
            .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("SMTP caído")));
        var handler = new ConfiguracionDeProgramaEnviadaNotificacionHandler(repo, notificador);

        var accion = () => handler.Handle(new DomainEventNotification<ConfiguracionDeProgramaEnviada>(
            new ConfiguracionDeProgramaEnviada(_programaId, _actorId, _ahora), _actorId, "Coordinador", "Envío"),
            CancellationToken.None);

        await accion.Should().NotThrowAsync();
    }

    [Fact]
    public async Task PublicadorDeEventos_PublicaCadaEventoConActorYLimpiaElAgregado()
    {
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], _ahora).Valor;
        var publisher = Substitute.For<IPublisher>();
        var actual = Substitute.For<IUsuarioActual>();
        actual.UsuarioId.Returns(_actorId);
        actual.Rol.Returns("Direccion");

        await PublicadorDeEventosDeDominio.PublicarAsync(publisher, actual, programa, "Justificación", CancellationToken.None);

        await publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<ProgramaDeBecaRegistrado>(o, n =>
                n.ActorId == _actorId && n.ActorRol == "Direccion" && n.Justificacion == "Justificación")),
            Arg.Any<CancellationToken>());
        programa.EventosDominio.Should().BeEmpty();
    }
}
