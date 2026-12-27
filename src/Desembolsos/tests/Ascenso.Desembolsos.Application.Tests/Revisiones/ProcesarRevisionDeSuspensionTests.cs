using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Revisiones;

public sealed class ProcesarRevisionDeSuspensionTests
{
    private readonly IRevisionDeSuspensionRepository _revisiones = Substitute.For<IRevisionDeSuspensionRepository>();
    private readonly IEventosProcesados _procesados = Substitute.For<IEventosProcesados>();
    private readonly Guid _becaId = Guid.NewGuid();
    private readonly Guid _suspensionId = Guid.NewGuid();
    private readonly Guid _programaId = Guid.NewGuid();
    private readonly DateOnly _fecha = new(2027, 1, 15);

    [Fact]
    public async Task Fecha_atrasada_no_sobrescribe_la_replica()
    {
        var becas = Substitute.For<IBecasParaPagosRepository>();
        var revision = RevisionDeSuspension.Registrar(_suspensionId, _becaId, _programaId,
            "PausaSolicitada", "Motivo", _fecha, DateTimeOffset.UtcNow, 9).Valor;
        _revisiones.ObtenerAsync(_suspensionId, default).Returns(revision);
        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados, becas);
        var evento = new AplicarFechaDeRevisionModificada(Guid.NewGuid(), _becaId, _suspensionId,
            _programaId, _fecha.AddDays(-1), 8);
        Assert.True((await handler.Handle(evento, default)).EsExito);
        Assert.Equal(_fecha, revision.FechaDeRevision);
        await becas.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default);
    }

    [Fact]
    public async Task ProcesarRevision_ConPosposicionPrevia_ConservaYAplicaVersionMasNueva()
    {
        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados);
        var cambio = new AplicarFechaDeRevisionModificada(Guid.NewGuid(), _becaId, _suspensionId,
            _programaId, _fecha.AddDays(3), 5);
        Assert.True((await handler.Handle(cambio, default)).EsExito);
        _revisiones.Received(1).Conservar(cambio);
        _revisiones.PosposicionAsync(_suspensionId, default).Returns(cambio);
        Assert.True((await handler.Handle(cambio with { EventoId = Guid.NewGuid(), VersionDeEstado = 4 }, default)).EsExito);
        _revisiones.Received(1).Conservar(Arg.Any<AplicarFechaDeRevisionModificada>());

        var alta = new RegistrarRevisionPorSuspension(Guid.NewGuid(), _becaId, _suspensionId,
            _programaId, "PausaSolicitada", "Motivo", _fecha, DateTimeOffset.UtcNow, 3);
        Assert.True((await handler.Handle(alta, default)).EsExito);
        _revisiones.Received(1).Agregar(Arg.Is<RevisionDeSuspension>(r =>
            r.FechaDeRevision == cambio.NuevaFecha && r.VersionDeEstado == 5));
    }

    [Theory]
    [InlineData("BecaReactivada")]
    [InlineData("BecaRevocada")]
    [InlineData("BecaConcluida")]
    public async Task ProcesarRevision_AlCerrarSuspension_ResuelveSoloRevisionesAnteriores(string tipo)
    {
        var anterior = RevisionDeSuspension.Registrar(_suspensionId, _becaId, _programaId,
            "PausaSolicitada", "Motivo", _fecha, DateTimeOffset.UtcNow, 3).Valor;
        var posterior = RevisionDeSuspension.Registrar(Guid.NewGuid(), _becaId, _programaId,
            "PausaSolicitada", "Otro", _fecha, DateTimeOffset.UtcNow, 7).Valor;
        _revisiones.VigentesPorBecaAsync(_becaId, default).Returns(new[] { anterior, posterior });
        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados);
        var cierre = new ResolverRevisionesPorEstadoDeBeca(Guid.NewGuid(), _becaId, tipo, 5);
        Assert.True((await handler.Handle(cierre, default)).EsExito);
        Assert.Equal(EstadoDeRevisionDeSuspension.Resuelta, anterior.Estado);
        Assert.Equal(EstadoDeRevisionDeSuspension.Vigente, posterior.Estado);
        _revisiones.Received(1).ConservarCierre(_becaId, 5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProcesarRevision_AlRecibirSuspension_RegistraFechaOIndefinida(bool indefinida)
    {
        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados);
        var fecha = indefinida ? (DateOnly?)null : _fecha;
        var evento = new RegistrarRevisionPorSuspension(Guid.NewGuid(), _becaId, _suspensionId,
            _programaId, "PausaSolicitada", "Motivo", fecha, DateTimeOffset.UtcNow, 3);

        Assert.True((await handler.Handle(evento, default)).EsExito);
        _revisiones.Received(1).Agregar(Arg.Is<RevisionDeSuspension>(r => r.FechaDeRevision == fecha));
    }

    [Fact]
    public async Task ProcesarRevision_ConEventoReentregado_NoDuplicaSuspension()
    {
        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados);
        var id = Guid.NewGuid();
        _procesados.YaProcesadoAsync(Arg.Any<string>(), id, default).Returns(true);
        var evento = new RegistrarRevisionPorSuspension(id, _becaId, _suspensionId,
            _programaId, "PausaSolicitada", "Motivo", _fecha, DateTimeOffset.UtcNow, 3);

        Assert.True((await handler.Handle(evento, default)).EsExito);
        _revisiones.DidNotReceive().Agregar(Arg.Any<RevisionDeSuspension>());
    }

    [Fact]
    public async Task FechaDeRevisionModificada_propaga_nueva_fecha_a_la_replica_suspendida()
    {
        var becas = Substitute.For<IBecasParaPagosRepository>();
        var replica = new BecaParaPagos(
            new BecaId(_becaId),
            BecarioId.Nuevo(),
            _programaId,
            null,
            EstadoDeLaBeca.Suspendida,
            Dinero.Crear(1000m, "USD").Valor,
            PeriodoAcademico.Crear("2026-1").Valor,
            true,
            true,
            3,
            DateTimeOffset.UtcNow,
            3,
            new SuspensionParaPagos(_suspensionId, "Academica", "Motivo", "Accion", null, true));
        becas.ObtenerAsync(new BecaId(_becaId), default).Returns(replica);

        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados, becas);
        var nuevaFecha = new DateOnly(2027, 3, 20);
        var evento = new AplicarFechaDeRevisionModificada(
            Guid.NewGuid(), _becaId, _suspensionId, _programaId, nuevaFecha, 4);

        Assert.True((await handler.Handle(evento, default)).EsExito);
        await becas.Received(1).ActualizarAsync(Arg.Is<BecaParaPagos>(b =>
            b.Suspension != null
            && b.Suspension.SuspensionId == _suspensionId
            && b.Suspension.FechaDeRevision == nuevaFecha
            && !b.Suspension.RevisionIndefinida), default);
    }
}
