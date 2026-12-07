using Ascenso.GestionDeBecas.Application;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests.Otorgamiento;

public class ProcesarCompromisoAprobadoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 17, 0, 0, TimeSpan.Zero);

    private readonly IBecaRepository _becas = Substitute.For<IBecaRepository>();
    private readonly IRegistroDeEventosProcesados _eventosProcesados = Substitute.For<IRegistroDeEventosProcesados>();
    private readonly IUnidadDeTrabajo _uow = Substitute.For<IUnidadDeTrabajo>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public ProcesarCompromisoAprobadoTests()
    {
        _reloj.Ahora.Returns(Ahora);
    }

    private ISender ConstruirSender()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_becas);
        services.AddSingleton(_eventosProcesados);
        services.AddSingleton(_uow);
        services.AddSingleton(_reloj);
        services.AddGestionDeBecasApplication();
        return services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    private static Beca CrearBecaOtorgada(bool exigeCompromiso = true)
    {
        var beca = Beca.Otorgar(
            new DatosDeOtorgamiento(
                BecaId.Nuevo(),
                OfertaId.Nuevo(),
                BecarioId.Nuevo(),
                PersonaId.Nuevo(),
                ProgramaId.Nuevo(),
                UniversidadId.Nuevo(),
                PeriodoAcademico.Crear("2026-1").Valor,
                Guid.NewGuid(),
                Dinero.Crear(1500m, "USD").Valor,
                8,
                exigeCompromiso),
            ContextoDeDecision.Crear(Guid.NewGuid(), "Integracion", Ahora.AddHours(-2), "Oferta aceptada").Valor).Valor;
        beca.LimpiarEventos();
        return beca;
    }

    private static ProcesarCompromisoAprobado ComandoPara(Beca beca) => new(
        EventoId: Guid.NewGuid(),
        CompromisoId: Guid.NewGuid(),
        BecaId: beca.Id.Valor,
        BecarioId: beca.BecarioId.Valor,
        ProgramaId: beca.ProgramaId.Valor,
        CoordinadorId: Guid.NewGuid(),
        ActorRol: "Coordinador",
        OcurridoEn: Ahora.AddMinutes(-5));

    [Fact]
    public async Task Activa_la_beca_Otorgada_por_becaId_y_marca_el_evento_procesado()
    {
        var beca = CrearBecaOtorgada(exigeCompromiso: true);
        var cmd = ComandoPara(beca);
        _becas.ObtenerPorIdConBloqueoAsync(beca.Id, Arg.Any<CancellationToken>()).Returns(beca);

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        beca.Estado.Should().Be(EstadoBeca.Activa);
        beca.CompromisoAprobado.Should().BeTrue();
        beca.PeriodosCubiertos.Should().Be(1);
        beca.VersionDeEstado.Should().Be(2);

        var activada = beca.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<BecaActivada>().Subject;
        activada.Decision.ActorId.Should().Be(cmd.CoordinadorId);
        activada.Decision.Rol.Should().Be("Coordinador");

        await _becas.Received(1).GuardarAsync(beca, Arg.Any<CancellationToken>());
        await _eventosProcesados.Received(1).MarcarProcesadoAsync(
            cmd.EventoId, ProcesarCompromisoAprobadoHandler.NombreManejador, Ahora, Arg.Any<CancellationToken>());
        await _uow.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Es_idempotente_si_el_eventoId_ya_fue_procesado()
    {
        var beca = CrearBecaOtorgada();
        var cmd = ComandoPara(beca);
        _eventosProcesados.YaFueProcesadoAsync(cmd.EventoId, ProcesarCompromisoAprobadoHandler.NombreManejador, Arg.Any<CancellationToken>())
            .Returns(true);

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        await _becas.DidNotReceive().ObtenerPorIdConBloqueoAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>());
        await _becas.DidNotReceive().GuardarAsync(Arg.Any<Beca>(), Arg.Any<CancellationToken>());
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Es_idempotente_si_la_beca_ya_esta_Activa_sin_emitir_otro_evento()
    {
        var beca = CrearBecaOtorgada(exigeCompromiso: true);
        beca.Activar(ContextoDeDecision.Crear(Guid.NewGuid(), "Coordinador", Ahora.AddMinutes(-10), "Aprobación previa").Valor);
        beca.LimpiarEventos();
        var versionPrevia = beca.VersionDeEstado;

        var cmd = ComandoPara(beca);
        _becas.ObtenerPorIdConBloqueoAsync(beca.Id, Arg.Any<CancellationToken>()).Returns(beca);

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        beca.Estado.Should().Be(EstadoBeca.Activa);
        beca.VersionDeEstado.Should().Be(versionPrevia);
        beca.EventosPendientes.Should().BeEmpty();

        await _eventosProcesados.Received(1).MarcarProcesadoAsync(
            cmd.EventoId, ProcesarCompromisoAprobadoHandler.NombreManejador, Ahora, Arg.Any<CancellationToken>());
        await _uow.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Devuelve_fallo_transitorio_sin_marcar_procesado_si_la_beca_aun_no_existe()
    {
        var becaInexistenteId = Guid.NewGuid();
        var cmd = new ProcesarCompromisoAprobado(
            EventoId: Guid.NewGuid(),
            CompromisoId: Guid.NewGuid(),
            BecaId: becaInexistenteId,
            BecarioId: Guid.NewGuid(),
            ProgramaId: Guid.NewGuid(),
            CoordinadorId: Guid.NewGuid());

        _becas.ObtenerPorIdConBloqueoAsync(new BecaId(becaInexistenteId), Arg.Any<CancellationToken>())
            .Returns((Beca?)null);

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(OtorgamientoErrors.CodigoBecaAunNoExiste);
        OtorgamientoErrors.EsFalloTransitorio(resultado.Error).Should().BeTrue();

        await _becas.DidNotReceive().GuardarAsync(Arg.Any<Beca>(), Arg.Any<CancellationToken>());
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).RevertirAsync(Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rechaza_sin_marcar_procesado_si_becarioId_o_programaId_no_coinciden_con_la_beca()
    {
        var beca = CrearBecaOtorgada();
        _becas.ObtenerPorIdConBloqueoAsync(beca.Id, Arg.Any<CancellationToken>()).Returns(beca);

        var cmdOtroBecario = ComandoPara(beca) with { BecarioId = Guid.NewGuid() };
        var r1 = await ConstruirSender().Send(cmdOtroBecario);

        r1.EsFallo.Should().BeTrue();
        beca.Estado.Should().Be(EstadoBeca.Otorgada);
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    public static IEnumerable<object[]> ComandosInvalidos()
    {
        var baseCmd = new ProcesarCompromisoAprobado(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        yield return [baseCmd with { EventoId = Guid.Empty }];
        yield return [baseCmd with { CompromisoId = Guid.Empty }];
        yield return [baseCmd with { BecaId = Guid.Empty }];
        yield return [baseCmd with { BecarioId = Guid.Empty }];
        yield return [baseCmd with { ProgramaId = Guid.Empty }];
        yield return [baseCmd with { CoordinadorId = Guid.Empty }];
    }

    [Theory]
    [MemberData(nameof(ComandosInvalidos))]
    public async Task Rechaza_sin_abrir_transaccion_ni_marcar_procesado_si_faltan_identificadores(ProcesarCompromisoAprobado cmd)
    {
        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.Datos");
        await _uow.DidNotReceive().IniciarTransaccionAsync(Arg.Any<CancellationToken>());
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }
}
