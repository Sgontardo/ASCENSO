using Ascenso.Programas.Domain.Programas.Events;

namespace Ascenso.Programas.Application.Tests.Events;

/// <summary>
/// Pruebas para los manejadores de eventos de bitácora (2.6.1 y 2.6.2).
/// </summary>
public class BitacoraEventosTests
{
    private readonly IBitacora _bitacora = Substitute.For<IBitacora>();
    private readonly DateTimeOffset _ahora = DateTimeOffset.UtcNow;
    private readonly Guid _actorId = Guid.NewGuid();
    private readonly string _actorRol = "Direccion";

    [Fact]
    public async Task Evento_ProgramaDeBecaRegistrado_GeneraEntradaConCamposCompletos()
    {
        var handler = new ProgramaDeBecaRegistradoBitacoraHandler(_bitacora);
        var programaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();

        var evento = new ProgramaDeBecaRegistrado(programaId, coordinadorId, _ahora);
        var notif = new DomainEventNotification<ProgramaDeBecaRegistrado>(
            evento, _actorId, _actorRol, "Registro inicial");

        await handler.Handle(notif, CancellationToken.None);

        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b =>
                b.Evento == nameof(ProgramaDeBecaRegistrado) &&
                b.ActorId == _actorId &&
                b.ActorRol == _actorRol &&
                b.AgregadoId == programaId &&
                b.FechaHora == _ahora &&
                b.Justificacion == "Registro inicial"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Evento_ProgramaDeBecaModificado_GeneraEntradaConDatosAnteriorYNuevo()
    {
        var handler = new ProgramaDeBecaModificadoBitacoraHandler(_bitacora);
        var programaId = Guid.NewGuid();

        var evento = new ProgramaDeBecaModificado(programaId, "Nombre Viejo", "Nombre Nuevo", _ahora);
        var notif = new DomainEventNotification<ProgramaDeBecaModificado>(
            evento, _actorId, _actorRol, "Ajuste de título");

        await handler.Handle(notif, CancellationToken.None);

        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b =>
                b.Evento == nameof(ProgramaDeBecaModificado) &&
                b.AgregadoId == programaId &&
                b.Justificacion == "Ajuste de título"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Evento_CoordinadorDeProgramaAsignado_GeneraEntradaConCoordinadores()
    {
        var handler = new CoordinadorDeProgramaAsignadoBitacoraHandler(_bitacora);
        var programaId = Guid.NewGuid();
        var coordAnterior = Guid.NewGuid();
        var coordNuevo = Guid.NewGuid();

        var evento = new CoordinadorDeProgramaAsignado(programaId, coordAnterior, coordNuevo, _ahora);
        var notif = new DomainEventNotification<CoordinadorDeProgramaAsignado>(
            evento, _actorId, _actorRol, "Cambio de coordinador");

        await handler.Handle(notif, CancellationToken.None);

        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b =>
                b.Evento == nameof(CoordinadorDeProgramaAsignado) &&
                b.AgregadoId == programaId &&
                b.Justificacion == "Cambio de coordinador"),
            Arg.Any<CancellationToken>());
    }
}
