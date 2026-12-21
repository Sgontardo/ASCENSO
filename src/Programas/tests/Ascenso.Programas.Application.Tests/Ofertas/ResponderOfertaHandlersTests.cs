using System.Text.Json;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Universidades;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Ofertas;

/// <summary>HU-35 tareas 3.1/3.3: aceptar, rechazar y consultar la oferta (CA-35.1 a CA-35.6).</summary>
public class ResponderOfertaHandlersTests
{
    private static readonly DateTimeOffset Emision = new(2026, 11, 30, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 14, 0, 0, TimeSpan.Zero);

    private readonly IOfertaRepository _ofertas = Substitute.For<IOfertaRepository>();
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IBecarioRepository _becarios = Substitute.For<IBecarioRepository>();
    private readonly ICompromisoRepository _compromisos = Substitute.For<ICompromisoRepository>();
    private readonly IBecasVigentesReader _becas = Substitute.For<IBecasVigentesReader>();
    private readonly IPostulacionesSeleccionadasReader _seleccionadas = Substitute.For<IPostulacionesSeleccionadasReader>();
    private readonly IUsuarioActual _postulante = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly Guid _postulanteId = Guid.NewGuid();
    private ProgramaDeBeca _programa = null!;
    private OfertaDeBeca _oferta = null!;

    public ResponderOfertaHandlersTests()
    {
        _postulante.UsuarioId.Returns(_postulanteId);
        _postulante.Rol.Returns(TiposDeUsuario.Postulante);
        _reloj.Ahora.Returns(Ahora);
        _becas.DelPostulanteAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns([]);
        _seleccionadas.IdentificacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns("V-12345678");
        Preparar(exigeCompromiso: false);
    }

    private void Preparar(bool exigeCompromiso, TipoCobertura cobertura = TipoCobertura.Parcial)
    {
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(2).Valor, DuracionEnPeriodos.Crear(4).Valor, false, exigeCompromiso, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(5_000m).Valor)], Emision).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(_programa, EstadoPrograma.Vigente);
        var configuracion = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion([], [], null,
            PlazosDelPrograma.Crear(10, exigeCompromiso ? 15 : null, 180, 20, 5).Valor,
            exigeCompromiso ? "Me comprometo a cumplir las condiciones." : null), exigeCompromiso).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(_programa, configuracion);

        var ofertaId = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        var reserva = _programa.Reservar(new SolicitudDeReserva(OrigenDeReserva.Oferta, ofertaId, periodo, 600m, ofertaId), Emision).Valor;
        _programa.LimpiarEventos();
        _oferta = OfertaDeBeca.Emitir(ofertaId,
            new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), _programa.Id, _postulanteId, Guid.NewGuid(), Guid.NewGuid(), periodo, OrigenDeOferta.Ranking),
            cobertura, 1_200m, Dinero.Crear(600m).Valor, 4, ["Promedio mínimo: 15"], exigeCompromiso, 10,
            ReferenciaDeArchivo.Crear($"cartas/{_programa.Id}/{ofertaId}.pdf", "application/pdf", 100).Valor, reserva.ReservaId!.Value, Emision).Valor;
        _oferta.LimpiarEventos();

        _ofertas.ObtenerPorIdAsync(_oferta.Id, Arg.Any<CancellationToken>()).Returns(_oferta);
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
    }

    private AceptarOfertaHandler Aceptar() => new(_ofertas, _programas, _becarios, _compromisos, _becas, _seleccionadas, _postulante, _reloj, _publisher);
    private RechazarOfertaHandler Rechazar() => new(_ofertas, _programas, _postulante, _reloj, _publisher);

    [Fact]
    public async Task HU68_AceptarOferta_PropagaNombreDelPostulanteAlBecarioHabilitado()
    {
        _seleccionadas.ObtenerNombreAsync(_oferta.PostulacionId, Arg.Any<CancellationToken>()).Returns("María Fernanda Rojas");

        var r = await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<BecarioHabilitado>(o,
            n => n.DomainEvent.Nombre == "María Fernanda Rojas")), Arg.Any<CancellationToken>());
        await _seleccionadas.Received(1).ObtenerNombreAsync(_oferta.PostulacionId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA351_AceptarSinCompromiso_HabilitaAlBecario_YPublica()
    {
        var r = await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.CompromisoPendiente.Should().BeFalse();
        _oferta.Estado.Should().Be(EstadoOferta.Aceptada);
        await _becarios.Received(1).AgregarAsync(Arg.Is<Becario>(b => b.Id == r.Valor.BecarioId && b.Identificacion == "V-12345678"
            && b.UsuarioId == _postulanteId), Arg.Any<CancellationToken>());
        await _compromisos.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<OfertaAceptada>(o, n => n.DomainEvent.BecaId == r.Valor.BecaId
            && !n.DomainEvent.ExigeCompromiso)), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<BecarioHabilitado>(o, _ => true)), Arg.Any<CancellationToken>());
        await _becas.Received(1).DelPostulanteAsync(_postulanteId, _oferta.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA352_AceptarConCompromiso_LoDejaPendiente()
    {
        Preparar(exigeCompromiso: true);

        var r = await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None);

        r.Valor.CompromisoPendiente.Should().BeTrue();
        r.Valor.FechaLimiteDeEntrega.Should().Be(new DateTimeOffset(2026, 12, 18, 23, 59, 59, TimeSpan.FromHours(-4)));
        await _compromisos.Received(1).AgregarAsync(Arg.Is<CompromisoDelBecario>(c => c.BecaId == r.Valor.BecaId && c.Estado == EstadoCompromiso.Pendiente
            && c.CoordinadorId == _programa.CoordinadorId && !c.HabilitaDesembolsos), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CompromisoRequerido>(o, _ => true)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompromisoSinTextoConfigurado_NoAcepta()
    {
        Preparar(exigeCompromiso: true);
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(_programa, null);

        (await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None)).Error.Should().Be(CompromisoErrors.TextoRequerido);
    }

    [Fact]
    public async Task CompromisoConProgramaInexistente_NoAcepta()
    {
        Preparar(exigeCompromiso: true);
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);

        (await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None)).Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    [Fact]
    public async Task IdentificacionDesconocida_NoHabilitaAlBecario()
    {
        _seleccionadas.IdentificacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((string?)null);

        (await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None)).Error.Should().Be(BecarioErrors.IdentificacionRequerida);
        _oferta.Estado.Should().Be(EstadoOferta.Emitida);
    }

    [Fact]
    public async Task Rechazar_ProgramaInexistente_YSinMotivo()
    {
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);

        var r = await Rechazar().Handle(new RechazarOfertaCommand(_oferta.Id, null), CancellationToken.None);

        (r.Valor.MontoLiberado, _oferta.Estado).Should().Be((0m, EstadoOferta.Rechazada));
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<OfertaRechazada>(o, n => n.Justificacion.Contains("HU-35"))), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BecarioExistente_SeReutiliza()
    {
        var existente = Becario.Habilitar(_postulanteId, _postulanteId, "V-12345678", Guid.NewGuid(), Emision).Valor;
        _becarios.ObtenerPorPostulanteAsync(_postulanteId, Arg.Any<CancellationToken>()).Returns(existente);

        var r = await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None);

        r.Valor.BecarioId.Should().Be(existente.Id);
        await _becarios.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task CA356_DobleBeneficio_ReglaB_NoAcepta()
    {
        Preparar(exigeCompromiso: false, cobertura: TipoCobertura.Total);
        _becas.DelPostulanteAsync(_postulanteId, _oferta.Id, Arg.Any<CancellationToken>()).Returns([new BecaVigente(Guid.NewGuid(), Guid.NewGuid(), true)]);

        (await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None)).Error.Should().Be(OfertaErrors.DobleBeneficio);
        _oferta.Estado.Should().Be(EstadoOferta.Emitida);
        await _becarios.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task RI352_ReglaANoSeRevalidaAlAceptar()
    {
        _becas.DelPostulanteAsync(_postulanteId, _oferta.Id, Arg.Any<CancellationToken>()).Returns([new BecaVigente(Guid.NewGuid(), _oferta.PeriodoAcademicoId, false)]);

        (await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task OfertaInexistente_OAjena()
    {
        (await Aceptar().Handle(new AceptarOfertaCommand(Guid.NewGuid()), CancellationToken.None)).Error.Should().Be(OfertaErrors.NoEncontrada);
        (await Rechazar().Handle(new RechazarOfertaCommand(Guid.NewGuid(), null), CancellationToken.None)).Error.Should().Be(OfertaErrors.NoEncontrada);

        _postulante.UsuarioId.Returns(Guid.NewGuid());
        (await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None)).Error.Should().Be(OfertaErrors.NoEsDelPostulante);
        (await Rechazar().Handle(new RechazarOfertaCommand(_oferta.Id, null), CancellationToken.None)).Error.Should().Be(OfertaErrors.NoEsDelPostulante);
    }

    [Fact]
    public async Task CA353_Rechazar_LiberaLaReserva()
    {
        var r = await Rechazar().Handle(new RechazarOfertaCommand(_oferta.Id, "Acepté otra beca"), CancellationToken.None);

        r.Valor.MontoLiberado.Should().Be(600m);
        _programa.Comprometido.Valor.Should().Be(0m);
        _programa.CupoDisponible.Should().Be(2);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<OfertaRechazada>(o, n => n.DomainEvent.Motivo == "Acepté otra beca")), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<PresupuestoLiberado>(o, n => n.DomainEvent.Monto == 600m)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FA5_RechazarYaAceptada_NoTieneEfecto()
    {
        await Aceptar().Handle(new AceptarOfertaCommand(_oferta.Id), CancellationToken.None);

        (await Rechazar().Handle(new RechazarOfertaCommand(_oferta.Id, null), CancellationToken.None)).Error.Codigo.Should().Be(OfertaErrors.CodigoYaRespondida);
        _programa.Comprometido.Valor.Should().Be(600m);
    }

    [Fact]
    public async Task Rechazar_SinReservaEnElPrograma_IgualQuedaRechazada()
    {
        _programa.Liberar(_oferta.Id, Guid.NewGuid(), Emision);
        var otro = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Otro").Valor, null, Guid.NewGuid(), Cobertura.Total(), Cupo.Crear(1).Valor,
            DuracionEnPeriodos.Crear(1).Valor, false, false, Guid.NewGuid(), [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1m).Valor)], Emision).Valor;
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(otro);

        var r = await Rechazar().Handle(new RechazarOfertaCommand(_oferta.Id, null), CancellationToken.None);

        (r.EsExito, r.Valor.MontoLiberado, _oferta.Estado).Should().Be((true, 0m, EstadoOferta.Rechazada));
    }

    [Fact]
    public async Task MiOferta_PropiaYAjena()
    {
        var r = await new MiOfertaHandler(_ofertas, _postulante).Handle(new MiOfertaQuery(_oferta.Id), CancellationToken.None);

        (r.Valor.Estado, r.Valor.MontoPorPeriodo, r.Valor.DuracionEnPeriodos, r.Valor.ExigeCompromiso).Should().Be(("Emitida", 600m, 4, false));
        r.Valor.Condiciones.Should().Equal("Promedio mínimo: 15");
        r.Valor.Carta.Should().EndWith(".pdf");
        JsonSerializer.Serialize(r.Valor).Should().Contain(_oferta.FechaLimiteDeRespuesta.Year.ToString()).And.Contain("Parcial");
        _postulante.UsuarioId.Returns(Guid.NewGuid());
        (await new MiOfertaHandler(_ofertas, _postulante).Handle(new MiOfertaQuery(_oferta.Id), CancellationToken.None)).Error.Should().Be(OfertaErrors.NoEncontrada);
    }

    [Theory]
    [InlineData(typeof(AceptarOfertaCommand))]
    [InlineData(typeof(RechazarOfertaCommand))]
    [InlineData(typeof(MiOfertaQuery))]
    public void SoloElPostulante_SinSegundoFactor(Type tipo)
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(tipo, typeof(RequiereTipoDeUsuarioAttribute))!;

        requisito.Permite(TiposDeUsuario.Postulante).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeFalse();
        requisito.Requiere2FA.Should().BeFalse();
    }

    [Fact]
    public async Task Bitacora_CuatroEventos()
    {
        var bitacora = Substitute.For<IBitacora>();
        await new OfertaAceptadaBitacoraHandler(bitacora).Handle(new DomainEventNotification<OfertaAceptada>(new OfertaAceptada(_oferta.Id, _programa.Id,
            Guid.NewGuid(), Guid.NewGuid(), _postulanteId, Guid.NewGuid(), Guid.NewGuid(), _oferta.UniversidadId, Guid.NewGuid(), 600m, 4, [], true, Ahora),
            Guid.NewGuid(), "Postulante", "x"), default);
        await new OfertaRechazadaBitacoraHandler(bitacora).Handle(new DomainEventNotification<OfertaRechazada>(new OfertaRechazada(_oferta.Id, _programa.Id,
            Guid.NewGuid(), Guid.NewGuid(), _postulanteId, "motivo", Ahora), Guid.NewGuid(), "Postulante", "x"), default);
        await new BecarioHabilitadoBitacoraHandler(bitacora).Handle(new DomainEventNotification<BecarioHabilitado>(new BecarioHabilitado(Guid.NewGuid(),
            _postulanteId, _postulanteId, _oferta.Id, Ahora), Guid.NewGuid(), "Postulante", "x"), default);
        await new CompromisoRequeridoBitacoraHandler(bitacora).Handle(new DomainEventNotification<CompromisoRequerido>(new CompromisoRequerido(Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), _oferta.Id, _programa.Id, Guid.NewGuid(), Ahora.AddDays(15), Ahora), Guid.NewGuid(), "Postulante", "x"), default);

        var entradas = bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().ToList();
        entradas.Select(e => e.Evento).Should().Equal(nameof(OfertaAceptada), nameof(OfertaRechazada), nameof(BecarioHabilitado), nameof(CompromisoRequerido));
        entradas[1].Justificacion.Should().Be("motivo");
    }
}
