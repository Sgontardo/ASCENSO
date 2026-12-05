using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class AplicarEventoDeBecaHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly IBecasParaPagosRepository _becas = Substitute.For<IBecasParaPagosRepository>();
    private readonly IBecaOtorgadaPort _respaldo = Substitute.For<IBecaOtorgadaPort>();
    private readonly IEventosProcesados _procesados = Substitute.For<IEventosProcesados>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    private readonly BecaId _beca = BecaId.Nuevo();
    private readonly BecarioId _becario = BecarioId.Nuevo();
    private readonly UniversidadId _universidad = UniversidadId.Nuevo();

    public AplicarEventoDeBecaHandlerTests()
    {
        _reloj.Ahora.Returns(Ahora);
        _procesados.YaProcesadoAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        SinBecaEnLaReplica();
        _respaldo.ObtenerAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(null));
    }

    private AplicarEventoDeBecaHandler Handler() => new(_becas, _respaldo, _procesados, _reloj);

    private void SinBecaEnLaReplica() =>
        _becas.ObtenerAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(null));

    private BecaParaPagos Existente(
        EstadoDeLaBeca estado = EstadoDeLaBeca.Otorgada, long version = 1, bool compromisoAprobado = false)
    {
        var beca = new BecaParaPagos(
            _beca, _becario, Guid.NewGuid(), _universidad, estado, Dinero.Crear(1200m, "USD").Valor,
            PeriodoAcademico.Crear("2026-1").Valor, true, compromisoAprobado, version, Ahora.AddDays(-1));
        _becas.ObtenerAsync(_beca, Arg.Any<CancellationToken>()).Returns(Task.FromResult<BecaParaPagos?>(beca));
        return beca;
    }

    private AplicarEventoDeBeca Otorgada(Guid? evento = null, long version = 1) => new(
        evento ?? Guid.NewGuid(), TipoDeEventoDeBeca.Otorgada, _beca.Valor, _becario.Valor, Guid.NewGuid(),
        _universidad.Valor, "2026-1", 1200m, "USD", true, version);

    private AplicarEventoDeBeca Activada(Guid? evento = null, long version = 2, string periodo = "2026-1",
        decimal monto = 1200m) => new(
        evento ?? Guid.NewGuid(), TipoDeEventoDeBeca.Activada, _beca.Valor, null, null, null,
        periodo, monto, "USD", false, version);

    private AplicarEventoDeBeca Renovada(long version = 5) => new(
        Guid.NewGuid(), TipoDeEventoDeBeca.Renovada, _beca.Valor, null, null, null,
        "2026-2", 1500m, "USD", false, version);

    // ── BecaOtorgada ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Otorgada_crea_la_replica_en_estado_Otorgada_sin_compromiso_aprobado()
    {
        var cmd = Otorgada();

        var r = await Handler().Handle(cmd, Ct);

        r.EsExito.Should().BeTrue();
        await _becas.Received(1).AgregarAsync(
            Arg.Is<BecaParaPagos>(b =>
                b.BecaId == _beca && b.BecarioId == _becario && b.UniversidadId == _universidad
                && b.Estado == EstadoDeLaBeca.Otorgada && b.CompromisoExigido && !b.CompromisoAprobado
                && b.MontoAprobadoDelPeriodo.Monto == 1200m && b.Periodo.Codigo == "2026-1"
                && b.VersionDeEstado == 1 && b.ActualizadaEn == Ahora),
            Arg.Any<CancellationToken>());
        await _procesados.Received(1).MarcarAsync("beca-otorgada", cmd.EventoId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Otorgada_sobre_una_beca_que_ya_esta_en_la_replica_no_la_cambia()
    {
        Existente(EstadoDeLaBeca.Activa, version: 2);

        var r = await Handler().Handle(Otorgada(), Ct);

        r.EsExito.Should().BeTrue();
        await _becas.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await _becas.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    // ── Idempotencia ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Un_evento_ya_procesado_no_cambia_nada()
    {
        var cmd = Activada();
        _procesados.YaProcesadoAsync("beca-activada", cmd.EventoId, Arg.Any<CancellationToken>()).Returns(true);

        var r = await Handler().Handle(cmd, Ct);

        r.EsExito.Should().BeTrue();
        await _becas.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default);
        await _becas.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
        await _procesados.DidNotReceiveWithAnyArgs().MarcarAsync(default!, default, default);
    }

    // ── BecaActivada ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Activada_marca_la_beca_Activa_y_el_compromiso_aprobado()
    {
        Existente(EstadoDeLaBeca.Otorgada, version: 1);
        var cmd = Activada(version: 2);

        var r = await Handler().Handle(cmd, Ct);

        r.EsExito.Should().BeTrue();
        await _becas.Received(1).ActualizarAsync(
            Arg.Is<BecaParaPagos>(b =>
                b.Estado == EstadoDeLaBeca.Activa && b.CompromisoAprobado && b.VersionDeEstado == 2
                && b.ActualizadaEn == Ahora && b.BecarioId == _becario),
            Arg.Any<CancellationToken>());
        await _procesados.Received(1).MarcarAsync("beca-activada", cmd.EventoId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(5)]
    [InlineData(4)]
    public async Task Un_evento_con_version_menor_o_igual_se_ignora_pero_se_marca_procesado(long version)
    {
        Existente(EstadoDeLaBeca.Renovada, version: 5);
        var cmd = Activada(version: version);

        var r = await Handler().Handle(cmd, Ct);

        r.EsExito.Should().BeTrue();
        await _becas.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
        await _procesados.Received(1).MarcarAsync("beca-activada", cmd.EventoId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(EstadoDeLaBeca.Revocada)]
    [InlineData(EstadoDeLaBeca.Concluida)]
    public async Task Una_beca_final_ignora_los_eventos_posteriores(EstadoDeLaBeca final)
    {
        Existente(final, version: 3);

        var r = await Handler().Handle(Activada(version: 9), Ct);

        r.EsExito.Should().BeTrue();
        await _becas.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task Activada_sin_beca_en_la_replica_usa_el_respaldo_y_la_agrega()
    {
        var respaldo = Existente(EstadoDeLaBeca.Otorgada, version: 1);
        SinBecaEnLaReplica();
        _respaldo.ObtenerAsync(_beca, Arg.Any<CancellationToken>()).Returns(Task.FromResult<BecaParaPagos?>(respaldo));

        var r = await Handler().Handle(Activada(version: 2), Ct);

        r.EsExito.Should().BeTrue();
        await _becas.Received(1).AgregarAsync(
            Arg.Is<BecaParaPagos>(b => b.Estado == EstadoDeLaBeca.Activa && b.VersionDeEstado == 2),
            Arg.Any<CancellationToken>());
        await _becas.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task Activada_sin_beca_en_ninguna_fuente_falla_para_que_el_emisor_reintente_y_no_marca()
    {
        var r = await Handler().Handle(Activada(), Ct);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be("Concurrencia.Conflicto");
        await _procesados.DidNotReceiveWithAnyArgs().MarcarAsync(default!, default, default);
    }

    // ── BecaRenovada ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Renovada_cambia_estado_periodo_y_monto_y_conserva_el_compromiso()
    {
        Existente(EstadoDeLaBeca.Activa, version: 2, compromisoAprobado: true);

        var r = await Handler().Handle(Renovada(version: 5), Ct);

        r.EsExito.Should().BeTrue();
        await _becas.Received(1).ActualizarAsync(
            Arg.Is<BecaParaPagos>(b =>
                b.Estado == EstadoDeLaBeca.Renovada && b.Periodo.Codigo == "2026-2"
                && b.MontoAprobadoDelPeriodo.Monto == 1500m && b.CompromisoAprobado && b.VersionDeEstado == 5),
            Arg.Any<CancellationToken>());
    }

    // ── Validación ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Periodo_con_formato_invalido_es_error_de_validacion_y_no_marca()
    {
        Existente();

        var r = await Handler().Handle(Activada(periodo: "abc"), Ct);

        r.Error.Codigo.Should().Be("Periodo.CodigoInvalido");
        await _procesados.DidNotReceiveWithAnyArgs().MarcarAsync(default!, default, default);
    }

    [Fact]
    public async Task Monto_con_tres_decimales_se_rechaza()
    {
        Existente();

        var r = await Handler().Handle(Activada(monto: 10.123m), Ct);

        r.Error.Codigo.Should().Be("Dinero.DemasiadosDecimales");
    }

    [Fact]
    public async Task Ids_vacios_son_error_de_validacion()
    {
        var r = await Handler().Handle(Activada() with { BecaId = Guid.Empty }, Ct);

        r.Error.Codigo.Should().Be("Validacion.Datos");
    }

    [Fact]
    public async Task Otorgada_sin_becario_o_programa_es_error_de_validacion()
    {
        var r = await Handler().Handle(Otorgada() with { BecarioId = null }, Ct);

        r.Error.Codigo.Should().Be("Validacion.Datos");
        await _becas.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }
}
