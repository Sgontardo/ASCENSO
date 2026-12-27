using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Revisiones;

public sealed class RegistrarAvisoDeRevisionVencidaTests
{
    private readonly IRevisionDeSuspensionRepository _revisiones = Substitute.For<IRevisionDeSuspensionRepository>();
    private readonly IBecasParaPagosRepository _becas = Substitute.For<IBecasParaPagosRepository>();
    private readonly IContextoDeBecaPort _contexto = Substitute.For<IContextoDeBecaPort>();
    private readonly IAlertasDeRevisionRepository _alertas = Substitute.For<IAlertasDeRevisionRepository>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly RevisionDeSuspension _revision;
    private readonly BecaParaPagos _replica;

    public RegistrarAvisoDeRevisionVencidaTests()
    {
        _reloj.Ahora.Returns(new DateTimeOffset(2027, 1, 16, 2, 0, 0, TimeSpan.Zero));
        _revision = RevisionDeSuspension.Registrar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "PausaSolicitada", "Pausa", new DateOnly(2027, 1, 15),
            new DateTimeOffset(2026, 12, 27, 2, 0, 0, TimeSpan.Zero), 3).Valor;
        _replica = new BecaParaPagos(new(_revision.BecaId), new(Guid.NewGuid()), _revision.ProgramaId, null,
            EstadoDeLaBeca.Suspendida, default!, default!, false, true, 3, _reloj.Ahora,
            Suspension: new(_revision.SuspensionId, "PausaSolicitada", "Pausa", "Verificar", _revision.FechaDeRevision, false));
        _revisiones.ObtenerAsync(_revision.SuspensionId, default).Returns(_revision);
        _becas.ObtenerAsync(_replica.BecaId, default).Returns(_replica);
    }

    private RegistrarAvisoDeRevisionVencidaHandler Handler() => new(_revisiones, _becas, _contexto, _alertas,
        _reloj, new(), TimeZoneInfo.FindSystemTimeZoneById("America/Caracas"),
        "https://portal.example/seguimiento/becas/{becaId}");

    [Fact]
    public async Task RegistrarAvisoDeRevision_ParaPausaVencida_CalculaDiasEnZonaDeNegocio()
    {
        var coordinador = Guid.NewGuid();
        _contexto.Obtener(_revision.BecaId, _revision.ProgramaId, default)
            .Returns(Result.Exito(new ContextoDeBeca(coordinador, "Becaria", "Programa")));

        Assert.True((await Handler().Handle(new(_revision.SuspensionId), default)).EsExito);
        _alertas.Received(1).Agregar(Arg.Is<AlertaDeRevisionDto>(a => a.DiasSuspendida == 20 &&
            a.CoordinadorId == coordinador && a.AccionEsperada!.Contains("estatus académico") &&
            a.Enlace.EndsWith(_revision.BecaId.ToString())));
        Assert.Equal(1, _revision.AvisosEnviados);
        Assert.True((await Handler().Handle(new(_revision.SuspensionId), default)).EsExito);
        await _contexto.Received(1).Obtener(_revision.BecaId, _revision.ProgramaId, default);
        await _becas.DidNotReceive().ActualizarAsync(Arg.Any<BecaParaPagos>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarAvisoDeRevision_ConFalloDeContexto_NoCuentaNiGeneraAviso()
    {
        _contexto.Obtener(_revision.BecaId, _revision.ProgramaId, default)
            .Returns(Result.Fallo<ContextoDeBeca>(Error.NoEncontrado("Contexto")));

        Assert.True((await Handler().Handle(new(_revision.SuspensionId), default)).EsFallo);
        Assert.Equal(0, _revision.AvisosEnviados);
        Assert.Empty(_revision.EventosPendientes);
        _alertas.DidNotReceive().Agregar(Arg.Any<AlertaDeRevisionDto>());
    }

    [Fact]
    public async Task RegistrarAvisoDeRevision_ConSuspensionAnterior_NoGeneraAviso()
    {
        _becas.ObtenerAsync(_replica.BecaId, default)
            .Returns(_replica with { Suspension = _replica.Suspension! with { SuspensionId = Guid.NewGuid() } });

        Assert.True((await Handler().Handle(new(_revision.SuspensionId), default)).EsExito);
        Assert.Equal(0, _revision.AvisosEnviados);
        await _contexto.DidNotReceive().Obtener(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarAvisoDeRevision_AlRepetirse_NoModificaReplicaNiCalendario()
    {
        var diaInicial = _reloj.Ahora;
        _contexto.Obtener(_revision.BecaId, _revision.ProgramaId, default)
            .Returns(Result.Exito(new ContextoDeBeca(Guid.NewGuid(), "Becaria", "Programa")));
        var handler = Handler();

        foreach (var dias in new[] { 0, 7, 14 })
        {
            _reloj.Ahora.Returns(diaInicial.AddDays(dias));
            Assert.True((await handler.Handle(new(_revision.SuspensionId), default)).EsExito);
        }

        Assert.Equal(3, _revision.AvisosEnviados);
        Assert.True(Assert.IsType<RevisionDeSuspensionVencida>(_revision.EventosPendientes.Last()).InformarADireccion);
        Assert.Equal(EstadoDeLaBeca.Suspendida, _replica.Estado);
        await _becas.DidNotReceive().ActualizarAsync(Arg.Any<BecaParaPagos>(), Arg.Any<CancellationToken>());
        await _becas.DidNotReceive().AgregarAsync(Arg.Any<BecaParaPagos>(), Arg.Any<CancellationToken>());
        Assert.DoesNotContain(_revision.EventosPendientes, evento => evento is not RevisionDeSuspensionVencida);
    }
}
