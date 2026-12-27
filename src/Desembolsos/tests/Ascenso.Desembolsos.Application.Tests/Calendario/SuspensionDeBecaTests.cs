using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class SuspensionDeBecaTests
{
    private readonly IBecasParaPagosRepository becas = Substitute.For<IBecasParaPagosRepository>();
    private readonly IBecaOtorgadaPort respaldo = Substitute.For<IBecaOtorgadaPort>();
    private readonly IEventosProcesados eventos = Substitute.For<IEventosProcesados>();
    private readonly IRepositorioDeSuspensiones puerto = Substitute.For<IRepositorioDeSuspensiones>();
    private readonly IConciliadorDePagos conciliador = Substitute.For<IConciliadorDePagos>();
    private readonly IReloj reloj = Substitute.For<IReloj>();
    private readonly BecaId id = BecaId.Nuevo();
    private readonly BecarioId becario = BecarioId.Nuevo();
    private readonly DateTimeOffset instante = DateTimeOffset.UtcNow.AddHours(-1);
    private readonly CancellationToken ct = CancellationToken.None;
    private BecaParaPagos? replica;
    private AplicarSuspensionDeBeca? pendiente;

    public SuspensionDeBecaTests()
    {
        becas.ObtenerAsync(id, ct).Returns(_ => replica);
        becas.When(b => b.ActualizarAsync(Arg.Any<BecaParaPagos>(), ct)).Do(c => replica = c.Arg<BecaParaPagos>());
        becas.When(b => b.AgregarAsync(Arg.Any<BecaParaPagos>(), ct)).Do(c => replica = c.Arg<BecaParaPagos>());
        puerto.When(p => p.ConservarAsync(Arg.Any<AplicarSuspensionDeBeca>(), ct)).Do(c => pendiente = c.Arg<AplicarSuspensionDeBeca>());
        puerto.PendientesAsync(id, ct).Returns(_ => (IReadOnlyList<AplicarSuspensionDeBeca>)(pendiente is null ? [] : [pendiente]));
        puerto.When(p => p.RetirarAsync(Arg.Any<Guid>(), ct)).Do(_ => pendiente = null);
        conciliador.ConciliarAsync(id, EstadoDeBecaParaCalendario.Suspendida, instante, ct).Returns(Result.Exito(0));
    }

    private AplicarEventoDeBecaHandler Handler() => new(becas, respaldo, eventos, reloj,
        new ProcesadorDeSuspensiones(puerto, conciliador, becas, eventos));

    private AplicarEventoDeBeca Base(TipoDeEventoDeBeca tipo, long version) => new(Guid.NewGuid(), tipo,
        id.Valor, becario.Valor, Guid.NewGuid(), null, "2026-1", 600, "USD", false, version);

    private AplicarSuspensionDeBeca Suspension() => new(Guid.NewGuid(), id, 3, 2, instante,
        new(Guid.NewGuid(), "PorIncumplimientoORevision", "Motivo", "Entregar informe", null, true));

    [Fact]
    public async Task ReactivarBeca_ConEventosRepetidos_EsCausalYNoDuplicaCierre()
    {
        var periodos = Substitute.For<IConsultaDePeriodo>();
        var revisiones = Substitute.For<IRevisionDeSuspensionRepository>();
        var handler = new BecaReactivadaHandler(puerto, becas, eventos, periodos, revisiones, reloj, TimeZoneInfo.Utc);
        var e = new AplicarReactivacionDeBeca(Guid.NewGuid(), id.Valor, becario.Valor, Guid.NewGuid(), Guid.NewGuid(),
            "2026-1", Guid.NewGuid(), 5, 3, instante);
        (await handler.Handle(e, ct)).EsFallo.Should().BeTrue();
        replica = new(id, becario, e.ProgramaId, null, EstadoDeLaBeca.Suspendida, Dinero.Crear(600,"USD").Valor,
            PeriodoAcademico.Crear("2026-1").Valor, false, false, 3, instante, 3, Suspension().Suspension);
        (await handler.Handle(e with { PeriodoAcademicoId = Guid.Empty }, ct)).EsFallo.Should().BeTrue();
        (await handler.Handle(e with { PeriodoVigente = null }, ct)).EsFallo.Should().BeTrue();
        (await handler.Handle(e, ct)).EsFallo.Should().BeTrue();
        replica.VersionFinanciera.Should().Be(3);
        periodos.CoincideAsync(e.PeriodoAcademicoId, replica.Periodo, DateOnly.FromDateTime(instante.Date), ct).Returns(true);
        (await handler.Handle(e, ct)).EsExito.Should().BeTrue();
        (await handler.Handle(e, ct)).EsExito.Should().BeTrue();
        replica.Estado.Should().Be(EstadoDeLaBeca.Activa);
        replica.Suspension.Should().BeNull();
        replica.VersionFinanciera.Should().Be(5);
        revisiones.Received(1).ConservarCierre(e.BecaId, 5);
        replica = replica with { Estado = EstadoDeLaBeca.Revocada, VersionDeEstado = 6, VersionFinanciera = 6 };
        (await handler.Handle(e with { EventoId = Guid.NewGuid() }, ct)).EsExito.Should().BeTrue();
        replica.Estado.Should().Be(EstadoDeLaBeca.Revocada);
        await becas.Received(1).ActualizarAsync(Arg.Any<BecaParaPagos>(), ct);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pendiente_hasta_v2_incluso_tras_reinicio(bool sinReplica)
    {
        var cmd = Suspension();
        if (!sinReplica)
            cmd = cmd with { Suspension = cmd.Suspension with
            {
                RevisionIndefinida = false,
                FechaDeRevision = new DateOnly(2027, 1, 15)
            } };
        if (!sinReplica)
            await Handler().Handle(Base(TipoDeEventoDeBeca.Otorgada, 1), ct);
        else
            respaldo.ObtenerAsync(id, ct).Returns(new BecaParaPagos(id, becario, Guid.NewGuid(), null,
                EstadoDeLaBeca.Suspendida, Dinero.Crear(600,"USD").Valor, PeriodoAcademico.Crear("2026-1").Valor,
                false, false, 3, instante));

        (await Handler().Handle(cmd, ct)).EsExito.Should().BeTrue();
        (await Handler().Handle(cmd, ct)).EsExito.Should().BeTrue();
        pendiente.Should().Be(cmd);
        await eventos.DidNotReceive().MarcarAsync("beca-suspendida", cmd.EventoId, ct);
        if (sinReplica)
        {
            replica.Should().BeNull();
            (await Handler().Handle(Base(TipoDeEventoDeBeca.Activada, 2), ct)).EsFallo.Should().BeTrue();
            await Handler().Handle(Base(TipoDeEventoDeBeca.Otorgada, 1), ct);
        }
        (await Handler().Handle(Base(TipoDeEventoDeBeca.Renovada, 5), ct)).EsFallo.Should().BeTrue();
        (await Handler().Handle(Base(TipoDeEventoDeBeca.Activada, 2), ct)).EsExito.Should().BeTrue();
        pendiente.Should().BeNull();
        replica!.Estado.Should().Be(EstadoDeLaBeca.Suspendida);
        replica.VersionFinanciera.Should().Be(3);
        replica.Suspension.Should().Be(cmd.Suspension);
        await eventos.Received(1).MarcarAsync("beca-suspendida", cmd.EventoId, ct);
        await puerto.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default);
        puerto.DidNotReceiveWithAnyArgs().EncolarResumen(default!, default);
        eventos.YaProcesadoAsync("beca-suspendida", cmd.EventoId, ct).Returns(true);
        await Handler().Handle(cmd, ct);
        await Handler().Handle(cmd with { EventoId = Guid.NewGuid() }, ct);
        await conciliador.Received(1).ConciliarAsync(id, EstadoDeBecaParaCalendario.Suspendida, instante, ct);
    }

    [Fact]
    public async Task La_suspension_v3_no_modifica_una_replica_activa_con_cursor_v4()
    {
        var posterior = new BecaParaPagos(id, becario, Guid.NewGuid(), null, EstadoDeLaBeca.Activa,
            Dinero.Crear(600, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor, false, false, 4, instante, 4);
        replica = posterior;
        var cmd = Suspension();
        (await Handler().Handle(cmd, ct)).EsExito.Should().BeTrue();
        replica.Should().BeSameAs(posterior);
        pendiente.Should().BeNull();
        await eventos.Received(1).MarcarAsync("beca-suspendida", cmd.EventoId, ct);
        await puerto.DidNotReceiveWithAnyArgs().CalendariosConBloqueoAsync(default, default);
        puerto.DidNotReceiveWithAnyArgs().EncolarResumen(default!, default);
        await conciliador.DidNotReceiveWithAnyArgs().ConciliarAsync(default, default, default, default);
    }

    [Fact]
    public async Task Fallo_de_conciliacion_se_propaga_sin_marcar()
    {
        await Handler().Handle(Base(TipoDeEventoDeBeca.Otorgada, 1), ct);
        await Handler().Handle(Base(TipoDeEventoDeBeca.Activada, 2), ct);
        var cmd = Suspension();
        var error = Error.Conflicto("Conciliación fallida");
        conciliador.ConciliarAsync(id, EstadoDeBecaParaCalendario.Suspendida, instante, ct).Returns(Result.Fallo<int>(error));
        (await Handler().Handle(cmd, ct)).Error.Should().Be(error);
        await eventos.DidNotReceive().MarcarAsync("beca-suspendida", cmd.EventoId, ct);
    }

    [Fact]
    public async Task Varios_calendarios_concilian_solo_el_pago_posterior_y_no_liberan_presupuesto()
    {
        await Handler().Handle(Base(TipoDeEventoDeBeca.Otorgada, 1), ct);
        await Handler().Handle(Base(TipoDeEventoDeBeca.Activada, 2), ct);
        var monto = Dinero.Crear(200, "USD").Valor;
        var fecha = new DateOnly(2026, 4, 1);
        var destino = Destinatario.ParaBecario(becario);
        Desembolso Programado() => Desembolso.Programar(monto, fecha, destino);
        Desembolso Pago(int minutos) => Desembolso.Reconstituir(DesembolsoId.Nuevo(), monto, fecha, destino,
            EstadoDesembolso.Pagado, null, confirmadoEn: instante.AddMinutes(minutos));
        CalendarioDeDesembolsos Calendario(string periodo, params Desembolso[] pagos) =>
            CalendarioDeDesembolsos.Reconstituir(CalendarioId.Nuevo(), id, becario, PeriodoAcademico.Crear(periodo).Valor,
                ModalidadDePago.Mensual, Dinero.Crear(1200, "USD").Valor, pagos);

        var programados = new[] { Programado(), Programado(), Programado() };
        var pagos = new[] { Pago(-1), Pago(0), Pago(1) };
        var yaDetenido = Desembolso.Reconstituir(DesembolsoId.Nuevo(), monto, fecha, destino, EstadoDesembolso.Detenido, null);
        var primero = Calendario("2026-1", programados[0], pagos[0], pagos[1], yaDetenido);
        var segundo = Calendario("2026-2", programados[1], programados[2], pagos[2]);
        var ajeno = Programado();
        var otro = CalendarioDeDesembolsos.Reconstituir(CalendarioId.Nuevo(), BecaId.Nuevo(), becario,
            PeriodoAcademico.Crear("2026-1").Valor, ModalidadDePago.Mensual, monto, [ajeno]);
        puerto.CalendariosConBloqueoAsync(id, ct).Returns(new[] { primero, segundo });
        puerto.CalendariosConBloqueoAsync(otro.BecaId, ct).Returns(new[] { otro });
        var casos = Substitute.For<IConciliacionDePagosRepository>();
        casos.ObtenerPagosConfirmadosAsync(id, ct).Returns(pagos.Select(p =>
            new PagoConfirmado(p.Id, becario, p.Monto, p.ConfirmadoEn!.Value)).ToArray());
        reloj.Ahora.Returns(instante.AddHours(1));
        var handler = new AplicarEventoDeBecaHandler(becas, respaldo, eventos, reloj,
            new ProcesadorDeSuspensiones(puerto, new ConciliadorDePagos(casos, reloj), becas, eventos));

        var suspension = Suspension();
        (await handler.Handle(suspension, ct)).EsExito.Should().BeTrue();
        (await handler.Handle(suspension with { EventoId = Guid.NewGuid() }, ct)).EsExito.Should().BeTrue();
        puerto.Received(1).EncolarResumen(Arg.Is<DesembolsosDetenidosPorSuspension>(r =>
            r.SuspensionId == suspension.Suspension.SuspensionId &&
            r.Desembolsos.Select(d => d.DesembolsoId).SequenceEqual(programados.Select(d => d.Id.Valor)) &&
            r.Desembolsos.Select(d => d.CalendarioId).Distinct().Count() == 2), instante);

        var emitidos = primero.EventosPendientes.Concat(segundo.EventosPendientes).ToList();
        emitidos.Should().AllBeOfType<DesembolsoDetenido>();
        emitidos.Cast<DesembolsoDetenido>().Select(e => e.DesembolsoId).Should().BeEquivalentTo(programados.Select(d => d.Id));
        programados.Should().OnlyContain(d => d.Estado == EstadoDesembolso.Detenido);
        programados.Sum(d => d.Monto.Monto).Should().Be(600);
        pagos.Should().OnlyContain(d => d.Estado == EstadoDesembolso.Pagado);
        ajeno.Estado.Should().Be(EstadoDesembolso.Programado);
        await puerto.Received(1).GuardarAsync(primero, ct);
        await puerto.Received(1).GuardarAsync(segundo, ct);
        await casos.Received(1).AgregarAsync(Arg.Any<ConciliacionDePago>(), ct);
        await casos.Received().AgregarAsync(Arg.Is<ConciliacionDePago>(c => c.DesembolsoId == pagos[2].Id
            && c.InstanteDelCambio == instante), ct);
    }

    [Fact]
    public void MediatR_resuelve_el_handler_existente_sin_adaptadores_de_suspension()
    {
        var services = new ServiceCollection();
        services.AgregarAplicacion();
        services.AddSingleton(becas);
        services.AddSingleton(respaldo);
        services.AddSingleton(eventos);
        services.AddSingleton(reloj);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IRequestHandler<AplicarEventoDeBeca, Result>>().Should().BeOfType<AplicarEventoDeBecaHandler>();
    }
}
