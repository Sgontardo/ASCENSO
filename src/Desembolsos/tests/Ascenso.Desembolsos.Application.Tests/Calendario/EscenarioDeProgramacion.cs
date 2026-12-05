using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

internal sealed class EscenarioDeProgramacion
{
    public static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);

    public IUsuarioActual Usuario { get; } = Substitute.For<IUsuarioActual>();
    public IBecasParaPagosRepository Becas { get; } = Substitute.For<IBecasParaPagosRepository>();
    public IBecaOtorgadaPort Respaldo { get; } = Substitute.For<IBecaOtorgadaPort>();
    public IConsultaDePeriodo Periodos { get; } = Substitute.For<IConsultaDePeriodo>();
    public IDatosDePagoRepository DatosDePago { get; } = Substitute.For<IDatosDePagoRepository>();
    public ICalendarioDesembolsosRepository Calendarios { get; } = Substitute.For<ICalendarioDesembolsosRepository>();
    public ICalendarioDeDesembolsosQueries Queries { get; } = Substitute.For<ICalendarioDeDesembolsosQueries>();
    public IAvisosAlBecario Avisos { get; } = Substitute.For<IAvisosAlBecario>();
    public IReloj Reloj { get; } = Substitute.For<IReloj>();

    public PlanificadorDeCalendario Planificador { get; } = new(new IEstrategiaDeCalendario[]
    {
        new EstrategiaMensual(), new EstrategiaPorSemestre(), new EstrategiaPagoDirectoALaUniversidad()
    });

    public BecaParaPagos Beca { get; private set; }
    public PeriodoDelCalendario Periodo { get; } = PeriodoDelCalendario.Crear(
        PeriodoAcademico.Crear("2026-1").Valor, new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30)).Valor;

    public EscenarioDeProgramacion()
    {
        Usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        Usuario.Tiene2FA.Returns(true);
        Reloj.Ahora.Returns(Ahora);

        Beca = new BecaParaPagos(
            BecaId.Nuevo(), BecarioId.Nuevo(), Guid.NewGuid(), UniversidadId.Nuevo(),
            EstadoDeLaBeca.Activa, Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor,
            false, false, 3, Ahora);

        UsarBeca(Beca);
        Periodos.ObtenerAsync(Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PeriodoDelCalendario?>(Periodo));
        DatosDePago.ExisteParaBecarioAsync(Arg.Any<BecarioId>(), Arg.Any<CancellationToken>()).Returns(true);
        Calendarios.ExisteAsync(Arg.Any<BecaId>(), Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(false);
        Respaldo.ObtenerAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(null));
        Periodos.ObtenerActualAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PeriodoDelCalendario?>(Periodo));
    }

    public void UsarBeca(BecaParaPagos beca)
    {
        Beca = beca;
        Becas.ObtenerAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(beca));
    }

    public void SinBecaEnLaReplica() =>
        Becas.ObtenerAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(null));

    public void SinDatosDePago() =>
        DatosDePago.ExisteParaBecarioAsync(Arg.Any<BecarioId>(), Arg.Any<CancellationToken>()).Returns(false);

    public ProgramarCalendarioHandler HandlerDeProgramar() =>
        new(Usuario, Becas, Respaldo, Periodos, DatosDePago, Calendarios, Avisos, Reloj);

    public AgregarDesembolsoAlCalendarioHandler HandlerDeAgregar() =>
        new(Usuario, Becas, Respaldo, Periodos, DatosDePago, Calendarios, Avisos, Reloj);

    public ObtenerBecasPorProgramarHandler HandlerDeBandeja() => new(Usuario, Periodos, Queries);

    public ProponerCalendarioHandler HandlerDeProponer() =>
        new(Usuario, Becas, Respaldo, Periodos, DatosDePago, Planificador);

    public static IReadOnlyList<DesembolsoSolicitado> CuatroDe300() => new[]
    {
        new DesembolsoSolicitado(300m, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario),
        new DesembolsoSolicitado(300m, new DateOnly(2026, 4, 1), TipoDeDestinatario.Becario),
        new DesembolsoSolicitado(300m, new DateOnly(2026, 5, 1), TipoDeDestinatario.Becario),
        new DesembolsoSolicitado(300m, new DateOnly(2026, 6, 1), TipoDeDestinatario.Becario)
    };

    /// <summary>Calendario ya guardado con 3 × 300 (900 de 1.200) y sin eventos pendientes.</summary>
    public CalendarioDeDesembolsos CalendarioExistenteCon900()
    {
        var condiciones = new CondicionesParaProgramar(
            Beca.BecaId, Beca.BecarioId, EstadoDeBecaParaCalendario.Activa, false, false, true);
        var destinatario = Destinatario.ParaBecario(Beca.BecarioId);
        var propuestas = new[]
        {
            new DesembolsoPropuesto(Dinero.Crear(300m, "USD").Valor, new DateOnly(2026, 3, 1), destinatario),
            new DesembolsoPropuesto(Dinero.Crear(300m, "USD").Valor, new DateOnly(2026, 4, 1), destinatario),
            new DesembolsoPropuesto(Dinero.Crear(300m, "USD").Valor, new DateOnly(2026, 5, 1), destinatario)
        };

        var calendario = CalendarioDeDesembolsos.Programar(
            condiciones, MontoAprobado.Crear(Beca.MontoAprobadoDelPeriodo, Beca.Periodo).Valor,
            Periodo, ModalidadDePago.Mensual, propuestas, Ahora).Valor;
        calendario.LimpiarEventos();

        Calendarios.ObtenerParaActualizarAsync(Arg.Any<BecaId>(), Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(calendario));
        return calendario;
    }
}
