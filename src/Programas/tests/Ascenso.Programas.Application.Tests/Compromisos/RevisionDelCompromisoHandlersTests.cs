using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Compromisos;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Compromisos;

/// <summary>HU-38 tareas 3.1/3.3: aprobar, rechazar y bandeja (CA-38.1 a CA-38.5, FA-3, RN-02).</summary>
public class RevisionDelCompromisoHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);

    private readonly ICompromisoRepository _compromisos = Substitute.For<ICompromisoRepository>();
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IBecarioRepository _becarios = Substitute.For<IBecarioRepository>();
    private readonly IConflictosDeInteres _conflictos = Substitute.For<IConflictosDeInteres>();
    private readonly IConsultaEstadoBeca _becas = Substitute.For<IConsultaEstadoBeca>();
    private readonly IVistaDePresupuesto _vista = Substitute.For<IVistaDePresupuesto>();
    private readonly IUsuarioActual _coordinador = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ProgramaDeBeca _programa;
    private readonly Becario _becario;
    private readonly CompromisoDelBecario _compromiso;

    public RevisionDelCompromisoHandlersTests()
    {
        var coordinadorId = Guid.NewGuid();
        _coordinador.UsuarioId.Returns(coordinadorId);
        _coordinador.Rol.Returns(TiposDeUsuario.Coordinador);
        _reloj.Ahora.Returns(Ahora);
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(), Cupo.Crear(2).Valor,
            DuracionEnPeriodos.Crear(4).Valor, false, true, coordinadorId, [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(5_000m).Valor)], Ahora).Valor;
        _becario = Becario.Habilitar(Guid.NewGuid(), Guid.NewGuid(), "V-12345678", Guid.NewGuid(), Ahora).Valor;
        _compromiso = CompromisoDelBecario.Requerir(Guid.NewGuid(), _becario.Id, Guid.NewGuid(), _programa.Id, coordinadorId, "texto", 15, Ahora.AddDays(-3)).Valor;
        _compromiso.Cargar(_becario.Id, ArchivoFirmado.Crear("compromisos/b/v1.pdf", "application/pdf", 100).Valor, Ahora.AddDays(-1));
        _compromiso.LimpiarEventos();

        _compromisos.ObtenerPorIdAsync(_compromiso.Id, Arg.Any<CancellationToken>()).Returns(_compromiso);
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _becarios.ObtenerPorIdAsync(_becario.Id, Arg.Any<CancellationToken>()).Returns(_becario);
        _becas.EstaOtorgadaAsync(_compromiso.BecaId, Arg.Any<CancellationToken>()).Returns(true);
    }

    private AprobarCompromisoHandler Aprobar() => new(_compromisos, _programas, _becarios, _conflictos, _becas, _coordinador, _reloj, _publisher);
    private RechazarCompromisoHandler Rechazar() => new(_compromisos, _programas, _becarios, _conflictos, _coordinador, _reloj, _publisher);

    [Fact]
    public async Task CA381_CA382_Aprobar_Publica_YHabilitaDesembolsos()
    {
        var r = await Aprobar().Handle(new AprobarCompromisoCommand(_compromiso.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        (_compromiso.Estado, _compromiso.HabilitaDesembolsos).Should().Be((EstadoCompromiso.Aprobado, true));
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CompromisoAprobado>(o, n => n.DomainEvent.BecaId == _compromiso.BecaId)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA383_Rechazar_ConMotivo()
    {
        (await Rechazar().Handle(new RechazarCompromisoCommand(_compromiso.Id, "falta la firma"), CancellationToken.None)).EsExito.Should().BeTrue();

        _compromiso.Estado.Should().Be(EstadoCompromiso.Rechazado);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CompromisoRechazado>(o, n => n.DomainEvent.Motivo == "falta la firma"
            && n.Justificacion == "falta la firma")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA384_RechazoSinMotivo_NoSeRegistra()
    {
        (await Rechazar().Handle(new RechazarCompromisoCommand(_compromiso.Id, ""), CancellationToken.None)).Error.Should().Be(CompromisoErrors.MotivoObligatorio);
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default!, default);
    }

    [Fact]
    public async Task CA385_Pendiente_NoSeAprueba_NiConsultaLaBeca()
    {
        var pendiente = CompromisoDelBecario.Requerir(Guid.NewGuid(), _becario.Id, Guid.NewGuid(), _programa.Id, _programa.CoordinadorId, "texto", 15, Ahora).Valor;
        _compromisos.ObtenerPorIdAsync(pendiente.Id, Arg.Any<CancellationToken>()).Returns(pendiente);

        (await Aprobar().Handle(new AprobarCompromisoCommand(pendiente.Id), CancellationToken.None)).Error.Should().Be(CompromisoErrors.NoEstaEnRevision);
        await _becas.DidNotReceiveWithAnyArgs().EstaOtorgadaAsync(default, default);
    }

    [Fact]
    public async Task FA3_BecaYaNoOtorgada_NoSeAprueba()
    {
        _becas.EstaOtorgadaAsync(_compromiso.BecaId, Arg.Any<CancellationToken>()).Returns(false);

        (await Aprobar().Handle(new AprobarCompromisoCommand(_compromiso.Id), CancellationToken.None)).Error.Should().Be(CompromisoErrors.BecaNoOtorgada);
        _compromiso.Estado.Should().Be(EstadoCompromiso.EnRevision);
    }

    [Fact]
    public async Task Inexistente_OtroCoordinador_ProgramaInexistente_YConflicto()
    {
        (await Aprobar().Handle(new AprobarCompromisoCommand(Guid.NewGuid()), CancellationToken.None)).Error.Should().Be(CompromisoErrors.NoEncontrado);

        _conflictos.TieneConflictoAsync(_coordinador.UsuarioId, _becario.PostulanteId, Arg.Any<CancellationToken>()).Returns(true);
        (await Aprobar().Handle(new AprobarCompromisoCommand(_compromiso.Id), CancellationToken.None)).Error.Should().Be(CompromisoErrors.ConflictoDeInteres);
        (await Rechazar().Handle(new RechazarCompromisoCommand(_compromiso.Id, "x"), CancellationToken.None)).Error.Should().Be(CompromisoErrors.ConflictoDeInteres);

        _coordinador.UsuarioId.Returns(Guid.NewGuid());
        (await Aprobar().Handle(new AprobarCompromisoCommand(_compromiso.Id), CancellationToken.None)).Error.Should().Be(ProgramaErrors.AccesoDenegado);

        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);
        (await Rechazar().Handle(new RechazarCompromisoCommand(_compromiso.Id, "x"), CancellationToken.None)).Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    [Fact]
    public async Task BecarioDesconocido_SinConflictoQueVerificar_SeAprueba()
    {
        _becarios.ObtenerPorIdAsync(_becario.Id, Arg.Any<CancellationToken>()).Returns((Becario?)null);

        (await Aprobar().Handle(new AprobarCompromisoCommand(_compromiso.Id), CancellationToken.None)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task Bandeja_SoloSusProgramas_SinConflictos()
    {
        var otroBecario = Becario.Habilitar(Guid.NewGuid(), Guid.NewGuid(), "V-1", Guid.NewGuid(), Ahora).Valor;
        var conConflicto = CompromisoDelBecario.Requerir(Guid.NewGuid(), otroBecario.Id, Guid.NewGuid(), _programa.Id, _programa.CoordinadorId, "texto", 15, Ahora).Valor;
        conConflicto.Cargar(otroBecario.Id, ArchivoFirmado.Crear("compromisos/c/v1.pdf", "application/pdf", 100).Valor, Ahora);
        var coordinadorId = _coordinador.UsuarioId;
        _vista.ListarAsync(coordinadorId, Arg.Any<CancellationToken>()).Returns([
            new PresupuestoDeProgramaDto(_programa.Id, "Beca Excelencia", coordinadorId, "Vigente", 0, 0, 0, 0, 0, 0, 0, 2, 2, Ahora)]);
        _compromisos.EnRevisionDeProgramasAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == _programa.Id), Arg.Any<CancellationToken>())
            .Returns([_compromiso, conConflicto]);
        _becarios.ObtenerPorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_becario, otroBecario]);
        _conflictos.PersonasConConflictoAsync(coordinadorId, Arg.Any<CancellationToken>()).Returns([otroBecario.PostulanteId]);

        var r = await new CompromisosPorRevisarHandler(_vista, _compromisos, _becarios, _conflictos, _coordinador)
            .Handle(new CompromisosPorRevisarQuery(), CancellationToken.None);

        var fila = r.Valor.Should().ContainSingle().Subject;
        (fila.CompromisoId, fila.Identificacion, fila.Programa, fila.Archivo, fila.NumeroDeVersion).Should()
            .Be((_compromiso.Id, "V-12345678", "Beca Excelencia", "compromisos/b/v1.pdf", 1));
        fila.CargadaEn.Should().Be(Ahora.AddDays(-1));
    }

    [Fact]
    public async Task Bandeja_BecarioYProgramaDesconocidos_UsanGuion()
    {
        var coordinadorId = _coordinador.UsuarioId;
        _vista.ListarAsync(coordinadorId, Arg.Any<CancellationToken>()).Returns([]);
        _compromisos.EnRevisionDeProgramasAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_compromiso]);
        _becarios.ObtenerPorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        _conflictos.PersonasConConflictoAsync(coordinadorId, Arg.Any<CancellationToken>()).Returns([]);

        var r = await new CompromisosPorRevisarHandler(_vista, _compromisos, _becarios, _conflictos, _coordinador)
            .Handle(new CompromisosPorRevisarQuery(), CancellationToken.None);

        var fila = r.Valor.Single();
        (fila.Identificacion, fila.Programa, fila.BecaId, fila.BecarioId, fila.ProgramaId).Should()
            .Be(("—", "—", _compromiso.BecaId, _becario.Id, _programa.Id));
    }

    [Theory]
    [InlineData(typeof(AprobarCompromisoCommand))]
    [InlineData(typeof(RechazarCompromisoCommand))]
    [InlineData(typeof(CompromisosPorRevisarQuery))]
    public void SoloElCoordinador_Con2FA(Type tipo)
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(tipo, typeof(RequiereTipoDeUsuarioAttribute))!;
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Becario).Should().BeFalse();
        requisito.Requiere2FA.Should().BeTrue();
    }

    [Fact]
    public async Task Bitacora_AprobadoYRechazado()
    {
        var bitacora = Substitute.For<IBitacora>();
        await new CompromisoAprobadoBitacoraHandler(bitacora).Handle(new DomainEventNotification<CompromisoAprobado>(new CompromisoAprobado(_compromiso.Id,
            _compromiso.BecaId, _becario.Id, _programa.Id, Guid.NewGuid(), Ahora), Guid.NewGuid(), "Coordinador", "Aprobación"), default);
        await new CompromisoRechazadoBitacoraHandler(bitacora).Handle(new DomainEventNotification<CompromisoRechazado>(new CompromisoRechazado(_compromiso.Id,
            _compromiso.BecaId, _becario.Id, _programa.Id, Guid.NewGuid(), "falta la firma", Ahora, Ahora), Guid.NewGuid(), "Coordinador", "falta la firma"), default);

        var entradas = bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().ToList();
        entradas.Select(e => e.Evento).Should().Equal(nameof(CompromisoAprobado), nameof(CompromisoRechazado));
        entradas[1].Justificacion.Should().Be("falta la firma");
    }
}
