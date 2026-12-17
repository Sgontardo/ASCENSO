using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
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
    public async Task ConservaUnaPosposicionAnteriorAlAltaYAplicaLaVersionMasNueva()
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
    public async Task ElCierreSoloResuelveRevisionesAnteriores(string tipo)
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
    public async Task RegistraLaSuspensionConSuFechaOComoIndefinida(bool indefinida)
    {
        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados);
        var fecha = indefinida ? (DateOnly?)null : _fecha;
        var evento = new RegistrarRevisionPorSuspension(Guid.NewGuid(), _becaId, _suspensionId,
            _programaId, "PausaSolicitada", "Motivo", fecha, DateTimeOffset.UtcNow, 3);

        Assert.True((await handler.Handle(evento, default)).EsExito);
        _revisiones.Received(1).Agregar(Arg.Is<RevisionDeSuspension>(r => r.FechaDeRevision == fecha));
    }

    [Fact]
    public async Task LaReentregaDelEventoNoRegistraOtraSuspension()
    {
        var handler = new ProcesarRevisionDeSuspensionHandler(_revisiones, _procesados);
        var id = Guid.NewGuid();
        _procesados.YaProcesadoAsync(Arg.Any<string>(), id, default).Returns(true);
        var evento = new RegistrarRevisionPorSuspension(id, _becaId, _suspensionId,
            _programaId, "PausaSolicitada", "Motivo", _fecha, DateTimeOffset.UtcNow, 3);

        Assert.True((await handler.Handle(evento, default)).EsExito);
        _revisiones.DidNotReceive().Agregar(Arg.Any<RevisionDeSuspension>());
    }
}
