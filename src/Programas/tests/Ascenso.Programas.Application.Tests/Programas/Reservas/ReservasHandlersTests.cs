using System.Text.Json;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Reservas;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Programas.Reservas;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Programas.Reservas;

/// <summary>HU-33 tareas 3.1 y 3.3: reservar, liberar y consultar reservas (CA-33.1, CA-33.2, CA-33.5).</summary>
public class ReservasHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo = Guid.NewGuid();

    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IUsuarioActual _servicio = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly ProgramaDeBeca _programa;

    public ReservasHandlersTests()
    {
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(1).Valor, DuracionEnPeriodos.Crear(4).Valor, false, true, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(5_000m).Valor)], Ahora).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(_programa, EstadoPrograma.Vigente);
        _programa.LimpiarEventos();

        _servicio.UsuarioId.Returns(Guid.NewGuid());
        _servicio.Rol.Returns(TiposDeUsuario.Integracion);
        _reloj.Ahora.Returns(Ahora);
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
    }

    private ReservarPresupuestoHandler Reservar() => new(_programas, _servicio, _reloj, _publisher);
    private LiberarReservaHandler Liberar() => new(_programas, _servicio, _reloj, _publisher);

    private static ReservarPresupuestoCommand Oferta(Guid programa, decimal monto, Guid? origen = null)
        => new(programa, OrigenDeReserva.Oferta, origen ?? Guid.NewGuid(), Periodo, monto, Guid.NewGuid());

    [Fact]
    public async Task CA331_ReservaAceptada_UsaElBloqueoYPublica()
    {
        var r = await Reservar().Handle(Oferta(_programa.Id, 1_200m), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Aceptada.Should().BeTrue();
        (r.Valor.Disponible, r.Valor.CupoDisponible).Should().Be((3_800m, 0));
        await _programas.Received(1).ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>());
        await _programas.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<PresupuestoReservado>(o, n => n.DomainEvent.Monto == 1_200m)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA332_Rechazo_EsExitoConElResultado_YPublicaElRechazo()
    {
        var r = await Reservar().Handle(Oferta(_programa.Id, 6_000m), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Aceptada.Should().BeFalse();
        r.Valor.Motivo.Should().Be(MotivoDeRechazo.PresupuestoInsuficiente);
        r.Valor.Disponible.Should().Be(5_000m);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<ReservaDePresupuestoRechazada>(o, _ => true)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProgramaInexistente_OErrorDeEntrada()
    {
        (await Reservar().Handle(Oferta(Guid.NewGuid(), 1m), CancellationToken.None)).Error.Should().Be(ProgramaErrors.NoEncontrado);
        (await Reservar().Handle(Oferta(_programa.Id, 0m), CancellationToken.None)).Error.Should().Be(ReservaErrors.MontoInvalido);
        (await Liberar().Handle(new LiberarReservaCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    [Fact]
    public async Task CA335_Liberar_DevuelveElMontoYPublica()
    {
        var oferta = Guid.NewGuid();
        await Reservar().Handle(Oferta(_programa.Id, 1_200m, oferta), CancellationToken.None);
        _publisher.ClearReceivedCalls();

        var r = await Liberar().Handle(new LiberarReservaCommand(_programa.Id, oferta, Guid.NewGuid()), CancellationToken.None);

        r.Valor.MontoLiberado.Should().Be(1_200m);
        r.Valor.Disponible.Should().Be(5_000m);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<PresupuestoLiberado>(o, _ => true)), Arg.Any<CancellationToken>());
        (await Liberar().Handle(new LiberarReservaCommand(_programa.Id, Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(ReservaErrors.NoEncontrada);
    }

    [Fact]
    public async Task Consulta_CifrasYReservas()
    {
        var oferta = Guid.NewGuid();
        await Reservar().Handle(Oferta(_programa.Id, 1_200m, oferta), CancellationToken.None);
        await Liberar().Handle(new LiberarReservaCommand(_programa.Id, oferta, Guid.NewGuid()), CancellationToken.None);
        await Reservar().Handle(new ReservarPresupuestoCommand(_programa.Id, OrigenDeReserva.Renovacion, Guid.NewGuid(), Periodo, 700m, Guid.NewGuid()), CancellationToken.None);

        var r = await new ReservasDelProgramaHandler(_programas).Handle(new ReservasDelProgramaQuery(_programa.Id), CancellationToken.None);

        r.Valor.PresupuestoTotal.Should().Be(5_000m);
        r.Valor.Comprometido.Should().Be(700m);
        r.Valor.Disponible.Should().Be(4_300m);
        r.Valor.CupoDisponible.Should().Be(1);
        r.Valor.Reservas.Select(x => x.Estado).Should().BeEquivalentTo(["Liberada", "Vigente"]);
        var json = JsonSerializer.Serialize(r.Valor);
        json.Should().Contain(oferta.ToString()).And.Contain("\"Origen\":\"Renovacion\"").And.Contain("\"OcupaCupo\":true")
            .And.Contain("\"Desembolsado\":0").And.Contain("\"Cupo\":1").And.Contain(_programa.Id.ToString());
        r.Valor.Reservas.Single(x => x.Estado == "Liberada").LiberadaEn.Should().Be(Ahora);
        (await new ReservasDelProgramaHandler(_programas).Handle(new ReservasDelProgramaQuery(Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    [Theory]
    [InlineData(typeof(ReservarPresupuestoCommand))]
    [InlineData(typeof(LiberarReservaCommand))]
    public void Reserva_OperacionesInternas_ExigeCuentaDeServicio(Type comando)
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(comando, typeof(RequiereTipoDeUsuarioAttribute))!;

        requisito.Permite(TiposDeUsuario.Integracion).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeFalse();
        requisito.Permite(TiposDeUsuario.Direccion).Should().BeFalse();
        typeof(IOperacionDelPrograma).IsAssignableFrom(comando).Should().BeFalse("el alcance cargaría el programa antes del bloqueo");
    }

    [Fact]
    public void Consulta_DireccionFinanzasYCoordinadorResponsable()
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(typeof(ReservasDelProgramaQuery), typeof(RequiereTipoDeUsuarioAttribute))!;

        requisito.Permite(TiposDeUsuario.Direccion).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.AdministradorFinanciero).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeTrue();
        typeof(IOperacionDelPrograma).IsAssignableFrom(typeof(ReservasDelProgramaQuery)).Should().BeTrue();
    }

    [Fact]
    public void Validar_ReservaOLiberacionSinDatos_IndicaCamposInvalidos()
    {
        new ReservarPresupuestoValidator().Validate(new ReservarPresupuestoCommand(Guid.Empty, OrigenDeReserva.Oferta, Guid.Empty, Guid.Empty, 0, Guid.Empty))
            .Errors.Select(e => e.PropertyName).Should().Contain(["ProgramaId", "OrigenId", "PeriodoAcademicoId", "Monto", "OperacionId"]);
        new LiberarReservaValidator().Validate(new LiberarReservaCommand(Guid.Empty, Guid.Empty, Guid.Empty))
            .Errors.Select(e => e.PropertyName).Should().Contain(["ProgramaId", "OrigenId", "OperacionId"]);
    }

    // ── Bitácora ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bitacora_ReservaRechazoYLiberacion()
    {
        var bitacora = Substitute.For<IBitacora>();
        var origen = Guid.NewGuid();
        await new PresupuestoReservadoBitacoraHandler(bitacora).Handle(new DomainEventNotification<PresupuestoReservado>(
            new PresupuestoReservado(_programa.Id, Guid.NewGuid(), "Oferta", origen, Periodo, 1_200m, 3_800m, 0, Ahora), Guid.NewGuid(), "Integracion", "Reserva"), CancellationToken.None);
        await new ReservaDePresupuestoRechazadaBitacoraHandler(bitacora).Handle(new DomainEventNotification<ReservaDePresupuestoRechazada>(
            new ReservaDePresupuestoRechazada(_programa.Id, "Oferta", origen, 1_200m, 1_000m, 0, "PresupuestoInsuficiente", Ahora), Guid.NewGuid(), "Integracion", "Reserva"), CancellationToken.None);
        await new PresupuestoLiberadoBitacoraHandler(bitacora).Handle(new DomainEventNotification<PresupuestoLiberado>(
            new PresupuestoLiberado(_programa.Id, Guid.NewGuid(), "Oferta", origen, 1_200m, 5_000m, Ahora), Guid.NewGuid(), "Integracion", "Liberacion"), CancellationToken.None);

        var entradas = bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().ToList();
        entradas.Select(e => e.Evento).Should().Equal(nameof(PresupuestoReservado), nameof(ReservaDePresupuestoRechazada), nameof(PresupuestoLiberado));
        entradas.Should().OnlyContain(e => e.AgregadoId == _programa.Id);
        JsonSerializer.Serialize(entradas[1].Datos).Should().Contain("1000").And.Contain("PresupuestoInsuficiente");
    }
}
