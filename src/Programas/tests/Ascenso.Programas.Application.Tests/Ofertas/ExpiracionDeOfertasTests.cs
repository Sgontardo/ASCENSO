using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Universidades;
using MediatR;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Programas.Application.Tests.Ofertas;

/// <summary>HU-36 tareas 3.1/3.3: proceso de expiración (CA-36.1, CA-36.3, CA-36.4; FA-1, FA-3).</summary>
public class ExpiracionDeOfertasTests
{
    private static readonly DateTimeOffset Emision = new(2026, 11, 30, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Medianoche = new(2026, 12, 11, 4, 0, 0, TimeSpan.Zero);   // 11-dic 00:00 en Caracas

    private readonly IOfertaRepository _ofertas = Substitute.For<IOfertaRepository>();
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly ITransaction _tx = Substitute.For<ITransaction>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ProgramaDeBeca _programa;

    public ExpiracionDeOfertasTests()
    {
        _reloj.Ahora.Returns(Medianoche);
        _uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(_tx);
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(3).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(5_000m).Valor)], Emision).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(_programa, EstadoPrograma.Vigente);
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
    }

    private OfertaDeBeca Oferta(decimal monto = 600m)
    {
        var id = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        var reserva = _programa.Reservar(new SolicitudDeReserva(OrigenDeReserva.Oferta, id, periodo, monto, id), Emision).Valor;
        var o = OfertaDeBeca.Emitir(id,
            new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), _programa.Id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), periodo, OrigenDeOferta.Ranking),
            TipoCobertura.Total, monto, Dinero.Crear(monto).Valor, 4, [], false, 10,
            ReferenciaDeArchivo.Crear("cartas/p/o.pdf", "application/pdf", 100).Valor, reserva.ReservaId!.Value, Emision).Valor;
        o.LimpiarEventos();
        _programa.LimpiarEventos();
        _ofertas.ObtenerPorIdAsync(o.Id, Arg.Any<CancellationToken>()).Returns(o);
        return o;
    }

    private ExpiracionDeOfertas Servicio() => new(_ofertas, _programas, _uow, _reloj, _publisher);

    [Fact]
    public async Task CA361_ExpiraYLibera_ConActorSistema()
    {
        var o = Oferta(600m);
        _ofertas.ObtenerIdsEmitidasVencidasAsync(Medianoche, Arg.Any<CancellationToken>()).Returns([o.Id]);

        var expiradas = await Servicio().ExpirarVencidasAsync(CancellationToken.None);

        expiradas.Should().Be(1);
        o.Estado.Should().Be(EstadoOferta.Expirada);
        _programa.Comprometido.Valor.Should().Be(0m);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(x => NotificacionDe.Es<OfertaExpirada>(x, n => n.ActorRol == UsuarioSistema.Rol)), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(x => NotificacionDe.Es<PresupuestoLiberado>(x, n => n.DomainEvent.Monto == 600m)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA363_RespondidaATiempo_OInexistente_SeOmite()
    {
        var aceptada = Oferta();
        aceptada.Aceptar(aceptada.PostulanteId, VerificacionDeDobleBeneficio.Permitida, Guid.NewGuid(), Guid.NewGuid(), Emision.AddDays(1));
        _ofertas.ObtenerIdsEmitidasVencidasAsync(Medianoche, Arg.Any<CancellationToken>()).Returns([aceptada.Id, Guid.NewGuid()]);

        (await Servicio().ExpirarVencidasAsync(CancellationToken.None)).Should().Be(0);

        aceptada.Estado.Should().Be(EstadoOferta.Aceptada);
        await _uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
        _programa.Comprometido.Valor.Should().Be(600m);
    }

    [Fact]
    public async Task ConflictoConUnaRespuestaSimultanea_SeOmiteYSigueConLasDemas()
    {
        var primera = Oferta();
        var segunda = Oferta();
        _ofertas.ObtenerIdsEmitidasVencidasAsync(Medianoche, Arg.Any<CancellationToken>()).Returns([primera.Id, segunda.Id]);
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(
            _ => throw new ConflictoDeConcurrenciaException("respuesta simultánea", new Exception()), _ => Task.CompletedTask);

        var expiradas = await Servicio().ExpirarVencidasAsync(CancellationToken.None);

        expiradas.Should().Be(1);
        await _tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProgramaInexistente_IgualExpira()
    {
        var o = Oferta();
        _ofertas.ObtenerIdsEmitidasVencidasAsync(Medianoche, Arg.Any<CancellationToken>()).Returns([o.Id]);
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);

        (await Servicio().ExpirarVencidasAsync(CancellationToken.None)).Should().Be(1);
        o.Estado.Should().Be(EstadoOferta.Expirada);
    }

    [Fact]
    public async Task Bitacora_OfertaExpirada()
    {
        var bitacora = Substitute.For<IBitacora>();
        var oferta = Guid.NewGuid();

        await new OfertaExpiradaBitacoraHandler(bitacora).Handle(new DomainEventNotification<OfertaExpirada>(
            new OfertaExpirada(oferta, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Emision.AddDays(10), Medianoche),
            Guid.Empty, UsuarioSistema.Rol, "Expiración"), CancellationToken.None);

        var entrada = bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().Single();
        (entrada.Evento, entrada.AgregadoId, entrada.ActorRol).Should().Be((nameof(OfertaExpirada), oferta, "Sistema"));
    }
}
