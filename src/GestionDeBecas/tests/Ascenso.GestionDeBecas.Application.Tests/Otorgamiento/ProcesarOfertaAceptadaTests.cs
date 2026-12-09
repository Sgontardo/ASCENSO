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

public class ProcesarOfertaAceptadaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 16, 0, 0, TimeSpan.Zero);

    private readonly IBecaRepository _becas = Substitute.For<IBecaRepository>();
    private readonly IRegistroDeEventosProcesados _eventosProcesados = Substitute.For<IRegistroDeEventosProcesados>();
    private readonly IConsultaDePeriodos _calendario = Substitute.For<IConsultaDePeriodos>();
    private readonly IUnidadDeTrabajo _uow = Substitute.For<IUnidadDeTrabajo>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public ProcesarOfertaAceptadaTests()
    {
        _reloj.Ahora.Returns(Ahora);
        _calendario.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(PeriodoAcademico.Crear("2026-1").Valor);
    }

    private ISender ConstruirSender(string monedaPorDefecto = "USD")
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_becas);
        services.AddSingleton(_eventosProcesados);
        services.AddSingleton(_calendario);
        services.AddSingleton(_uow);
        services.AddSingleton(_reloj);
        services.AddGestionDeBecasApplication(new OpcionesDeGestionDeBecas { MonedaPorDefecto = monedaPorDefecto });
        return services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    private static ProcesarOfertaAceptada ComandoValido(bool exigeCompromiso = true) => new(
        EventoId: Guid.NewGuid(),
        BecaId: Guid.NewGuid(),
        OfertaId: Guid.NewGuid(),
        BecarioId: Guid.NewGuid(),
        PersonaId: Guid.NewGuid(),
        PostulanteId: null,
        ProgramaId: Guid.NewGuid(),
        UniversidadId: Guid.NewGuid(),
        PeriodoAcademicoId: Guid.NewGuid(),
        Periodo: "2026-1",
        MontoPorPeriodo: 1800.50m,
        Moneda: null,
        DuracionEnPeriodos: 8,
        ExigeCompromiso: exigeCompromiso,
        ActorId: Guid.NewGuid(),
        ActorRol: "Postulante",
        OcurridoEn: Ahora.AddMinutes(-1));

    [Fact]
    public async Task Crea_la_beca_Otorgada_con_el_mismo_becaId_cuando_exige_compromiso()
    {
        var cmd = ComandoValido(exigeCompromiso: true);
        Beca? guardada = null;
        await _becas.GuardarAsync(Arg.Do<Beca>(b => guardada = b), Arg.Any<CancellationToken>());

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        guardada.Should().NotBeNull();
        guardada!.Id.Valor.Should().Be(cmd.BecaId);
        guardada.OfertaId.Valor.Should().Be(cmd.OfertaId);
        guardada.BecarioId.Valor.Should().Be(cmd.BecarioId);
        guardada.PersonaId.Valor.Should().Be(cmd.PersonaId!.Value);
        guardada.ProgramaId.Valor.Should().Be(cmd.ProgramaId);
        guardada.UniversidadId.Valor.Should().Be(cmd.UniversidadId);
        guardada.PeriodoActual.Codigo.Should().Be("2026-1");
        guardada.PeriodoAcademicoId.Should().Be(cmd.PeriodoAcademicoId);
        guardada.MontoAprobadoDelPeriodo.Should().Be(Dinero.Crear(1800.50m, "USD").Valor);
        guardada.DuracionEnPeriodos.Should().Be(8);
        guardada.Estado.Should().Be(EstadoBeca.Otorgada);
        guardada.VersionDeEstado.Should().Be(1);
        guardada.PeriodosCubiertos.Should().Be(0);
        guardada.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<BecaOtorgada>();

        await _eventosProcesados.Received(1).MarcarProcesadoAsync(
            cmd.EventoId, ProcesarOfertaAceptadaHandler.NombreManejador, Ahora, Arg.Any<CancellationToken>());
        await _uow.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Activa_inmediatamente_la_beca_cuando_no_exige_compromiso()
    {
        var cmd = ComandoValido(exigeCompromiso: false);
        Beca? guardada = null;
        await _becas.GuardarAsync(Arg.Do<Beca>(b => guardada = b), Arg.Any<CancellationToken>());

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        guardada.Should().NotBeNull();
        guardada!.Id.Valor.Should().Be(cmd.BecaId);
        guardada.Estado.Should().Be(EstadoBeca.Activa);
        guardada.PeriodosCubiertos.Should().Be(1);
        guardada.VersionDeEstado.Should().Be(2);
        guardada.CompromisoExigido.Should().BeFalse();
        guardada.CompromisoAprobado.Should().BeFalse();
        guardada.EventosPendientes.Select(e => e.GetType())
            .Should().Equal(typeof(BecaOtorgada), typeof(BecaActivada));
    }

    [Fact]
    public async Task Usa_postulanteId_como_respaldo_de_personaId_y_respeta_moneda_configurada()
    {
        var postulanteId = Guid.NewGuid();
        var cmd = ComandoValido() with { PersonaId = null, PostulanteId = postulanteId, ActorId = null, ActorRol = null };
        Beca? guardada = null;
        await _becas.GuardarAsync(Arg.Do<Beca>(b => guardada = b), Arg.Any<CancellationToken>());

        var resultado = await ConstruirSender(monedaPorDefecto: "EUR").Send(cmd);

        resultado.EsExito.Should().BeTrue();
        guardada!.PersonaId.Valor.Should().Be(postulanteId);
        guardada.MontoAprobadoDelPeriodo.Moneda.Should().Be("EUR");
        var otorgada = guardada.EventosPendientes.OfType<BecaOtorgada>().Single();
        otorgada.Decision.ActorId.Should().Be(postulanteId);
        otorgada.Decision.Rol.Should().Be("Integracion");
    }

    [Fact]
    public async Task Es_idempotente_si_el_eventoId_ya_fue_procesado()
    {
        var cmd = ComandoValido();
        _eventosProcesados.YaFueProcesadoAsync(cmd.EventoId, ProcesarOfertaAceptadaHandler.NombreManejador, Arg.Any<CancellationToken>())
            .Returns(true);

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        await _becas.DidNotReceive().GuardarAsync(Arg.Any<Beca>(), Arg.Any<CancellationToken>());
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Es_idempotente_por_ofertaId_cuando_llega_otro_eventoId_para_la_misma_oferta()
    {
        var cmd = ComandoValido();
        var existente = Beca.Otorgar(
            new DatosDeOtorgamiento(
                new BecaId(cmd.BecaId),
                new OfertaId(cmd.OfertaId),
                new BecarioId(cmd.BecarioId),
                new PersonaId(cmd.PersonaId!.Value),
                new ProgramaId(cmd.ProgramaId),
                new UniversidadId(cmd.UniversidadId),
                PeriodoAcademico.Crear(cmd.Periodo).Valor,
                cmd.PeriodoAcademicoId,
                Dinero.Crear(cmd.MontoPorPeriodo, "USD").Valor,
                cmd.DuracionEnPeriodos,
                cmd.ExigeCompromiso),
            ContextoDeDecision.Crear(cmd.PersonaId.Value, "Integracion", Ahora, "Oferta aceptada").Valor).Valor;
        existente.LimpiarEventos();

        _becas.ObtenerPorOfertaIdAsync(new OfertaId(cmd.OfertaId), Arg.Any<CancellationToken>())
            .Returns(existente);

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        await _becas.DidNotReceive().GuardarAsync(Arg.Any<Beca>(), Arg.Any<CancellationToken>());
        await _eventosProcesados.Received(1).MarcarProcesadoAsync(
            cmd.EventoId, ProcesarOfertaAceptadaHandler.NombreManejador, Ahora, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Falla_con_conflicto_si_el_becaId_ya_pertenece_a_otra_oferta()
    {
        var cmd = ComandoValido();
        var deOtraOferta = Beca.Otorgar(
            new DatosDeOtorgamiento(
                new BecaId(cmd.BecaId),
                OfertaId.Nuevo(),
                new BecarioId(cmd.BecarioId),
                new PersonaId(cmd.PersonaId!.Value),
                new ProgramaId(cmd.ProgramaId),
                new UniversidadId(cmd.UniversidadId),
                PeriodoAcademico.Crear("2026-1").Valor,
                cmd.PeriodoAcademicoId,
                Dinero.Crear(1000m, "USD").Valor,
                4,
                true),
            ContextoDeDecision.Crear(cmd.PersonaId.Value, "Integracion", Ahora, "Oferta previa").Valor).Valor;

        _becas.ObtenerPorIdAsync(new BecaId(cmd.BecaId), Arg.Any<CancellationToken>()).Returns(deOtraOferta);

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Concurrencia.Conflicto");
        await _becas.DidNotReceive().GuardarAsync(Arg.Any<Beca>(), Arg.Any<CancellationToken>());
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resuelve_el_codigo_de_periodo_en_Calendario_por_periodoAcademicoId_cuando_no_viene_en_el_evento()
    {
        var cmd = ComandoValido(exigeCompromiso: true) with { Periodo = null };
        _calendario.ObtenerPorIdAsync(cmd.PeriodoAcademicoId, Arg.Any<CancellationToken>())
            .Returns(PeriodoAcademico.Crear("2026-2").Valor);

        Beca? guardada = null;
        await _becas.GuardarAsync(Arg.Do<Beca>(b => guardada = b), Arg.Any<CancellationToken>());

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        guardada.Should().NotBeNull();
        guardada!.PeriodoActual.Codigo.Should().Be("2026-2");
        await _calendario.Received(1).ObtenerPorIdAsync(cmd.PeriodoAcademicoId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Si_Calendario_falla_al_resolver_el_periodo_devuelve_fallo_transitorio_sin_marcar_procesado()
    {
        var cmd = ComandoValido(exigeCompromiso: true) with { Periodo = null };
        _calendario.ObtenerPorIdAsync(cmd.PeriodoAcademicoId, Arg.Any<CancellationToken>())
            .Returns(OtorgamientoErrors.CalendarioNoDisponible("Servicio de calendario no responde."));

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsFallo.Should().BeTrue();
        OtorgamientoErrors.EsFalloTransitorio(resultado.Error).Should().BeTrue();
        await _becas.DidNotReceive().GuardarAsync(Arg.Any<Beca>(), Arg.Any<CancellationToken>());
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Si_el_evento_trae_periodo_explicito_no_consulta_Calendario()
    {
        var cmd = ComandoValido(exigeCompromiso: true) with { Periodo = "2027-1" };

        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsExito.Should().BeTrue();
        await _calendario.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    public static IEnumerable<object[]> ComandosConDatosFaltantesOInvalidos()
    {
        var baseCmd = ComandoValido();
        yield return [baseCmd with { EventoId = Guid.Empty }];
        yield return [baseCmd with { BecaId = Guid.Empty }];
        yield return [baseCmd with { OfertaId = Guid.Empty }];
        yield return [baseCmd with { BecarioId = Guid.Empty }];
        yield return [baseCmd with { PersonaId = null, PostulanteId = null }];
        yield return [baseCmd with { PersonaId = Guid.Empty, PostulanteId = Guid.Empty }];
        yield return [baseCmd with { ProgramaId = Guid.Empty }];
        yield return [baseCmd with { UniversidadId = Guid.Empty }];
        yield return [baseCmd with { PeriodoAcademicoId = Guid.Empty }];
        yield return [baseCmd with { Periodo = "2026-V" }];
        yield return [baseCmd with { MontoPorPeriodo = 0m }];
        yield return [baseCmd with { MontoPorPeriodo = -10m }];
        yield return [baseCmd with { MontoPorPeriodo = 100.123m }];
        yield return [baseCmd with { Moneda = "INVALIDA" }];
        yield return [baseCmd with { DuracionEnPeriodos = 0 }];
    }

    [Theory]
    [MemberData(nameof(ComandosConDatosFaltantesOInvalidos))]
    public async Task Rechaza_sin_marcar_procesado_ni_confirmar_si_faltan_datos_obligatorios(ProcesarOfertaAceptada cmd)
    {
        var resultado = await ConstruirSender().Send(cmd);

        resultado.EsFallo.Should().BeTrue();
        await _becas.DidNotReceive().GuardarAsync(Arg.Any<Beca>(), Arg.Any<CancellationToken>());
        await _eventosProcesados.DidNotReceive().MarcarProcesadoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().ConfirmarAsync(Arg.Any<CancellationToken>());
    }
}
