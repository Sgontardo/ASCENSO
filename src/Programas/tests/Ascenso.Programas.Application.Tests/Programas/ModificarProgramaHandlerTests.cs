using System.Reflection;
using Ascenso.Programas.Domain.Programas.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Programas;

/// <summary>
/// Pruebas para ModificarProgramaHandler (2.4.1, FA-5, FA-5b).
/// </summary>
public class ModificarProgramaHandlerTests
{
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ModificarProgramaHandler _handler;

    private readonly DateTimeOffset _ahora = DateTimeOffset.UtcNow;
    private readonly Guid _programaId = Guid.NewGuid();
    private readonly Guid _periodoId = Guid.NewGuid();

    public ModificarProgramaHandlerTests()
    {
        _reloj.Ahora.Returns(_ahora);
        _actual.UsuarioId.Returns(Guid.NewGuid());
        _actual.Rol.Returns("Direccion");

        _handler = new ModificarProgramaHandler(_programas, _actual, _reloj, _publisher);
    }

    private ProgramaDeBeca CrearProgramaEnConfiguracion()
    {
        var prog = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Original").Valor,
            null,
            _periodoId,
            Cobertura.Total(),
            Cupo.Crear(10).Valor,
            DuracionEnPeriodos.Crear(4).Valor,
            false,
            false,
            Guid.NewGuid(),
            new[] { new NuevoAporte(Guid.NewGuid(), Dinero.Crear(20000m).Valor) },
            _ahora).Valor;

        return prog;
    }

    [Fact]
    public async Task Handle_FA5_EnConfiguracion_ModificaDatosYPublicaEvento()
    {
        var programa = CrearProgramaEnConfiguracion();
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        _programas.ExisteNombreAsync(_periodoId, "Beca Modificada", Arg.Any<CancellationToken>()).Returns(false);

        var cmd = new ModificarProgramaCommand(
            programa.Id,
            "Beca Modificada",
            "Nueva descripción",
            new CoberturaDto(TipoCobertura.Parcial, Porcentaje: 75),
            Cupo: 15,
            DuracionPeriodos: 6,
            PermiteAcumulacion: true,
            ExigeCompromiso: false,
            Justificacion: "Ajuste de cupo y porcentaje por solicitud de la Dirección.");

        var res = await _handler.Handle(cmd, CancellationToken.None);

        res.EsExito.Should().BeTrue();
        programa.Nombre.Valor.Should().Be("Beca Modificada");
        programa.Cupo.Valor.Should().Be(15);
        programa.Descripcion.Should().Be("Nueva descripción");

        await _publisher.Received(1).Publish(
            Arg.Is<object>(e => e is DomainEventNotification<ProgramaDeBecaModificado> &&
                ((DomainEventNotification<ProgramaDeBecaModificado>)e).Justificacion == cmd.Justificacion),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FA5b_EnEstadoVigente_FallaConModificacionNoPermitida()
    {
        var programa = CrearProgramaEnConfiguracion();
        // Simular cambio a estado Vigente vía reflexión
        var propEstado = typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!;
        propEstado.SetValue(programa, EstadoPrograma.Vigente);

        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);

        var cmd = new ModificarProgramaCommand(
            programa.Id,
            "Nuevo Nombre",
            null,
            new CoberturaDto(TipoCobertura.Total),
            Cupo: 20,
            DuracionPeriodos: 4,
            PermiteAcumulacion: false,
            ExigeCompromiso: false,
            Justificacion: "Intento de cambio en vigente");

        var res = await _handler.Handle(cmd, CancellationToken.None);

        res.EsFallo.Should().BeTrue();
        res.Error.Codigo.Should().Be("Programa.ModificacionNoPermitida");

        await _publisher.DidNotReceive().Publish(Arg.Any<object>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FA5b_EnEstadoVigente_PermiteAumentarSoloElCupo()
    {
        var programa = CrearProgramaEnConfiguracion();
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(programa, EstadoPrograma.Vigente);
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);

        var cmd = new ModificarProgramaCommand(programa.Id, programa.Nombre.Valor, programa.Descripcion,
            new CoberturaDto(TipoCobertura.Total), 20, 4, false, false, "Ampliación del programa");

        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        programa.Cupo.Valor.Should().Be(20);
        programa.Estado.Should().Be(EstadoPrograma.Vigente);
        await _publisher.Received(1).Publish(
            Arg.Is<object>(e => e is DomainEventNotification<ProgramaDeBecaModificado> &&
                ((DomainEventNotification<ProgramaDeBecaModificado>)e).DomainEvent.CupoAnterior == 10 &&
                ((DomainEventNotification<ProgramaDeBecaModificado>)e).DomainEvent.CupoNuevo == 20),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FA5b_EnEstadoVigente_RechazaReducirCupo()
    {
        var programa = CrearProgramaEnConfiguracion();
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(programa, EstadoPrograma.Vigente);
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var cmd = new ModificarProgramaCommand(programa.Id, programa.Nombre.Valor, programa.Descripcion,
            new CoberturaDto(TipoCobertura.Total), 8, 4, false, false, "Reducción del programa");

        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ProgramaErrors.CupoNoAumenta);
        programa.Cupo.Valor.Should().Be(10);
        await _publisher.DidNotReceive().Publish(Arg.Any<object>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NombreRepetidoAlModificar_Falla()
    {
        var programa = CrearProgramaEnConfiguracion();
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        _programas.ExisteNombreAsync(_periodoId, "Beca Existente", Arg.Any<CancellationToken>()).Returns(true);

        var cmd = new ModificarProgramaCommand(
            programa.Id,
            "Beca Existente",
            null,
            new CoberturaDto(TipoCobertura.Total),
            Cupo: 10,
            DuracionPeriodos: 4,
            PermiteAcumulacion: false,
            ExigeCompromiso: false,
            Justificacion: "Cambio de nombre");

        var res = await _handler.Handle(cmd, CancellationToken.None);

        res.EsFallo.Should().BeTrue();
        res.Error.Codigo.Should().Be("Programa.NombreRepetido");
    }

    [Fact]
    public async Task Handle_ProgramaNoExiste_Falla()
    {
        _programas.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);

        var cmd = new ModificarProgramaCommand(
            Guid.NewGuid(), "Nombre", null, new CoberturaDto(TipoCobertura.Total),
            10, 4, false, false, "Justificacion");

        var res = await _handler.Handle(cmd, CancellationToken.None);

        res.EsFallo.Should().BeTrue();
        res.Error.Codigo.Should().Be("Programa.NoEncontrado");
    }

    [Fact]
    public async Task Handle_Modificar_PublicaEventoConActor()
    {
        var programa = CrearProgramaEnConfiguracion();
        programa.LimpiarEventos();
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        _programas.ExisteNombreAsync(_periodoId, "Beca Para Outbox", Arg.Any<CancellationToken>()).Returns(false);

        var r = await _handler.Handle(new ModificarProgramaCommand(programa.Id, "Beca Para Outbox", null,
            new CoberturaDto(TipoCobertura.Total), 10, 4, false, false, "Ajuste de nombre"), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await _publisher.Received(1).Publish(
            Arg.Is<object>(e => e is DomainEventNotification<ProgramaDeBecaModificado> &&
                ((DomainEventNotification<ProgramaDeBecaModificado>)e).ActorId == _actual.UsuarioId),
            Arg.Any<CancellationToken>());
    }
}
