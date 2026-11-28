namespace Ascenso.Programas.Application.Tests.Programas;

/// <summary>
/// Pruebas unitarias con Mocks para RegistrarProgramaHandler (2.3.1 a 2.3.9).
/// </summary>
public class RegistrarProgramaHandlerTests
{
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IPeriodoAcademicoReader _periodos = Substitute.For<IPeriodoAcademicoReader>();
    private readonly IDonanteReader _donantes = Substitute.For<IDonanteReader>();
    private readonly IUsuarioReader _usuarios = Substitute.For<IUsuarioReader>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IBitacora _bitacora = Substitute.For<IBitacora>();
    private readonly IBandejaDeSalida _bandeja = Substitute.For<IBandejaDeSalida>();
    private readonly INotificador _notificador = Substitute.For<INotificador>();

    private readonly RegistrarProgramaHandler _handler;
    private readonly DateTimeOffset _ahora = new(2026, 11, 16, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _periodoId = Guid.NewGuid();
    private readonly Guid _coordinadorId = Guid.NewGuid();
    private readonly Guid _donante1Id = Guid.NewGuid();
    private readonly Guid _donante2Id = Guid.NewGuid();

    public RegistrarProgramaHandlerTests()
    {
        _reloj.Ahora.Returns(_ahora);
        _actual.UsuarioId.Returns(Guid.NewGuid());
        _actual.Rol.Returns("Direccion");
        _actual.Tiene2FA.Returns(true);

        // Precondiciones por defecto para camino feliz
        _periodos.ExisteAsync(_periodoId, Arg.Any<CancellationToken>()).Returns(true);
        _usuarios.EsCoordinadorAsync(_coordinadorId, Arg.Any<CancellationToken>()).Returns(true);
        _programas.ExisteNombreAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _donantes.ObtenerInactivosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());
        // HU-29: el lector real solo devuelve como activos a los donantes registrados y Activos.
        _donantes.ObtenerActivosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<IEnumerable<Guid>>().ToList());

        _handler = new RegistrarProgramaHandler(
            _programas, _periodos, _donantes, _usuarios, _actual, _reloj, _bitacora, _notificador, _bandeja);
    }

    private RegistrarProgramaCommand CrearComandoValido() => new(
        Nombre: "Beca Excelencia",
        Descripcion: "Programa de prueba",
        PeriodoInicioId: _periodoId,
        Cobertura: new CoberturaDto(TipoCobertura.Parcial, Porcentaje: 50),
        Cupo: 10,
        DuracionPeriodos: 4,
        PermiteAcumulacion: false,
        ExigeCompromiso: false,
        CoordinadorId: _coordinadorId,
        Aportes: new List<AporteDto>
        {
            new(_donante1Id, 30000m),
            new(_donante2Id, 20000m)
        });

    // ── 2.3.2 Mock-test CA-26.1: Camino feliz ─────────────────────────────────

    [Fact]
    public async Task Handle_CA2601_CaminoFeliz_GuardaProgramaYDevuelvePresupuesto50000()
    {
        var cmd = CrearComandoValido();

        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.PresupuestoTotal.Should().Be(50000m);
        resultado.Valor.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        resultado.Valor.Nombre.Should().Be("Beca Excelencia");
        resultado.Valor.Aportes.Should().HaveCount(2);

        // Se persiste en repositorio
        await _programas.Received(1).AgregarAsync(
            Arg.Is<ProgramaDeBeca>(p => p.PresupuestoTotal.Valor == 50000m && p.CoordinadorId == _coordinadorId),
            Arg.Any<CancellationToken>());

        // Se registra en bitácora
        await _bitacora.Received(1).RegistrarAsync(
            Arg.Is<BitacoraEntry>(b => b.Evento == "ProgramaDeBecaRegistrado" && b.ActorId == _actual.UsuarioId),
            Arg.Any<CancellationToken>());
    }

    // ── 2.3.3 Mock-test CA-26.3 / FA-1: Nombre repetido en el periodo ─────────

    [Fact]
    public async Task Handle_CA2603_FA1_NombreRepetidoEnPeriodo_FallaYNoGuarda()
    {
        _programas.ExisteNombreAsync(_periodoId, "Beca Excelencia", Arg.Any<CancellationToken>())
            .Returns(true);

        var cmd = CrearComandoValido();
        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.NombreRepetido");

        await _programas.DidNotReceive().AgregarAsync(Arg.Any<ProgramaDeBeca>(), Arg.Any<CancellationToken>());
        await _bitacora.DidNotReceive().RegistrarAsync(Arg.Any<BitacoraEntry>(), Arg.Any<CancellationToken>());
    }

    // ── 2.3.4 Mock-test FA-1b: Mismo nombre en otro periodo ───────────────────

    [Fact]
    public async Task Handle_FA1b_MismoNombreEnOtroPeriodo_EsExito()
    {
        var otroPeriodoId = Guid.NewGuid();
        _periodos.ExisteAsync(otroPeriodoId, Arg.Any<CancellationToken>()).Returns(true);
        _programas.ExisteNombreAsync(otroPeriodoId, "Beca Excelencia", Arg.Any<CancellationToken>()).Returns(false);

        var cmd = CrearComandoValido() with { PeriodoInicioId = otroPeriodoId };
        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _programas.Received(1).AgregarAsync(Arg.Any<ProgramaDeBeca>(), Arg.Any<CancellationToken>());
    }

    // ── 2.3.5 Mock-test FA-3: Donante inactivo ────────────────────────────────

    [Fact]
    public async Task Handle_HU29_DonanteNoRegistrado_FallaYNoGuarda()
    {
        // HU-29 (design decisión 5): un aporte inicial solo puede venir de un donante registrado.
        _donantes.ObtenerActivosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _donante1Id });

        var resultado = await _handler.Handle(CrearComandoValido(), CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.DonanteNoRegistrado");
        await _programas.DidNotReceive().AgregarAsync(Arg.Any<ProgramaDeBeca>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FA3_DonanteInactivo_FallaYNoGuarda()
    {
        _donantes.ObtenerInactivosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _donante1Id });

        var cmd = CrearComandoValido();
        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.DonanteInactivo");

        await _programas.DidNotReceive().AgregarAsync(Arg.Any<ProgramaDeBeca>(), Arg.Any<CancellationToken>());
    }

    // ── 2.3.6 Mock-test: Periodo inexistente ──────────────────────────────────

    [Fact]
    public async Task Handle_PeriodoInexistente_FallaYNoGuarda()
    {
        _periodos.ExisteAsync(_periodoId, Arg.Any<CancellationToken>()).Returns(false);

        var cmd = CrearComandoValido();
        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.PeriodoInexistente");

        await _programas.DidNotReceive().AgregarAsync(Arg.Any<ProgramaDeBeca>(), Arg.Any<CancellationToken>());
    }

    // ── 2.3.7 Mock-test: Usuario asignado no es Coordinador ───────────────────

    [Fact]
    public async Task Handle_UsuarioNoEsCoordinador_FallaYNoGuarda()
    {
        _usuarios.EsCoordinadorAsync(_coordinadorId, Arg.Any<CancellationToken>()).Returns(false);

        var cmd = CrearComandoValido();
        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Programa.CoordinadorInvalido");

        await _programas.DidNotReceive().AgregarAsync(Arg.Any<ProgramaDeBeca>(), Arg.Any<CancellationToken>());
    }

    // ── 2.3.8 Mock-test CA-26.5: Se despacha notificación al Coordinador ──────

    [Fact]
    public async Task Handle_CA2605_DespachaNotificacionAlCoordinador()
    {
        var cmd = CrearComandoValido();

        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _notificador.Received(1).NotificarCoordinadorAsync(
            _coordinadorId,
            "Beca Excelencia",
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    // ── 2.3.9 Mock-test: Falla de notificación no invalida el registro ────────

    [Fact]
    public async Task Handle_FallaNotificacion_RegistroPermaneceValido()
    {
        _notificador
            .When(n => n.NotificarCoordinadorAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(_ => throw new InvalidOperationException("Servicio de correo caído"));

        var cmd = CrearComandoValido();

        var resultado = await _handler.Handle(cmd, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.PresupuestoTotal.Should().Be(50000m);
        await _programas.Received(1).AgregarAsync(Arg.Any<ProgramaDeBeca>(), Arg.Any<CancellationToken>());
    }

    // ── Verificación con RegistrarProgramaDeBecaCommand y Handler derivado ───

    [Fact]
    public async Task Handle_RegistrarProgramaDeBecaCommand_EjecutaConExito()
    {
        var handlerDeBeca = new RegistrarProgramaDeBecaCommandHandler(_handler);

        var cmd = new RegistrarProgramaDeBecaCommand(
            Nombre: "Beca Talento UCAB",
            Descripcion: null,
            PeriodoInicioId: _periodoId,
            Cobertura: new CoberturaDto(TipoCobertura.Total),
            Cupo: 5,
            DuracionPeriodos: 2,
            PermiteAcumulacion: true,
            ExigeCompromiso: false,
            CoordinadorId: _coordinadorId,
            Aportes: new List<AporteDto> { new(_donante1Id, 15000m) });

        var resultado = await handlerDeBeca.Handle(cmd, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.PresupuestoTotal.Should().Be(15000m);
    }

    [Fact]
    public async Task Handle_CambioTecnico_EntregaProgramaDeBecaRegistradoALaBandejaDeSalida()
    {
        var resultado = await _handler.Handle(CrearComandoValido(), CancellationToken.None);

        await _bandeja.Received(1).AgregarAsync(
            Arg.Is<Ascenso.Programas.Domain.Shared.DomainEvent>(e =>
                e is Ascenso.Programas.Domain.Programas.Events.ProgramaDeBecaRegistrado
                && ((Ascenso.Programas.Domain.Programas.Events.ProgramaDeBecaRegistrado)e).ProgramaId == resultado.Valor.Id),
            _actual.UsuarioId, "Direccion", Arg.Any<CancellationToken>());
    }
}
