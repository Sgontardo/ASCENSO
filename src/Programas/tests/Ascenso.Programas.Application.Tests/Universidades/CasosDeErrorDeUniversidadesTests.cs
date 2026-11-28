using System.Text;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Universidades;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Universidades;

/// <summary>
/// HU-30 tarea 6.2: caminos de rechazo de los casos de uso (FA-2, datos faltantes, universidad inexistente) y de las
/// consultas, para que ningún error quede sin probar.
/// </summary>
public class CasosDeErrorDeUniversidadesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo = Guid.NewGuid();
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 convenio");

    private readonly IUniversidadAliadaRepository _universidades = Substitute.For<IUniversidadAliadaRepository>();
    private readonly IAlmacenDeDocumentos _almacen = Substitute.For<IAlmacenDeDocumentos>();
    private readonly IPeriodoAcademicoReader _periodos = Substitute.For<IPeriodoAcademicoReader>();
    private readonly ICompensaciones _compensaciones = Substitute.For<ICompensaciones>();
    private readonly IServicioOtp _otp = Substitute.For<IServicioOtp>();
    private readonly IProgramasQueUsanUniversidad _programas = Substitute.For<IProgramasQueUsanUniversidad>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public CasosDeErrorDeUniversidadesTests()
    {
        _actual.UsuarioId.Returns(Guid.NewGuid());
        _actual.Rol.Returns("Direccion");
        _reloj.Ahora.Returns(Ahora);
        _periodos.ExisteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        _almacen.GuardarAsync(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => ReferenciaDeArchivo.Crear(ci.ArgAt<string>(1), ci.ArgAt<string>(2), ci.ArgAt<byte[]>(0).Length).Valor);
        _uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<ITransaction>());
    }

    private static DatosBancariosDto Banco(string cuenta = "01050123450000001234") => new("Banco Mercantil", TipoDeCuenta.Corriente, cuenta, "UCAB");

    private static RegistrarUniversidadAliadaCommand Valido() => new("Universidad Católica Andrés Bello", "J-00012345-0",
        new ConvenioDto("Convenio marco de becas", new DateOnly(2026, 1, 1), new DateOnly(2028, 12, 31)),
        new DocumentoDto(Pdf, "convenio.pdf", "application/pdf"),
        [new CarreraConCostoDto("Derecho", Periodo, 1_200m)],
        new ContactoDesignadoDto("María Gómez", "Coordinadora", "becas@ucab.edu.ve", "0212-4074444"),
        Banco(), null);

    private RegistrarUniversidadAliadaHandler Registrar() => new(_universidades, _almacen, _periodos, _compensaciones, _actual, _reloj, _publisher);

    public static TheoryData<string, string> RegistrosInvalidos => new()
    {
        { "nombre", "Universidad.NombreInvalido" },
        { "convenioNulo", "Convenio.ResumenInvalido" },
        { "resumen", "Convenio.ResumenInvalido" },
        { "documentoNulo", "Convenio.DocumentoInvalido" },
        { "documentoNoPdf", "Convenio.DocumentoInvalido" },
        { "carreraNula", "Carrera.NombreInvalido" },
        { "carreraNombre", "Carrera.NombreInvalido" },
        { "costoDecimales", "Costo.MontoInvalido" },
        { "contactoNulo", "Universidad.ContactoInvalido" },
        { "bancoNulo", "Universidad.DatosBancariosInvalidos" },
        { "integracion", "Universidad.IntegracionInvalida" }
    };

    [Theory]
    [MemberData(nameof(RegistrosInvalidos))]
    public async Task FA2_RegistroConDatosInvalidos_SeRechazaSinGuardarElDocumento(string caso, string codigo)
    {
        var v = Valido();
        var cmd = caso switch
        {
            "nombre" => v with { Nombre = "U" },
            "convenioNulo" => v with { Convenio = null! },
            "resumen" => v with { Convenio = v.Convenio with { Resumen = "corto" } },
            "documentoNulo" => v with { Documento = null! },
            "documentoNoPdf" => v with { Documento = v.Documento with { TipoMime = "image/png" } },
            "carreraNula" => v with { Carreras = [null!] },
            "carreraNombre" => v with { Carreras = [new CarreraConCostoDto("D", Periodo, 1m)] },
            "costoDecimales" => v with { Carreras = [new CarreraConCostoDto("Derecho", Periodo, 1.001m)] },
            "contactoNulo" => v with { Contacto = null! },
            "bancoNulo" => v with { DatosBancarios = null! },
            "integracion" => v with { Integracion = new IntegracionAcademicaDto("ftp://x", FormatoDeNotas.Numerica, 0, 20) },
            _ => throw new ArgumentOutOfRangeException(nameof(caso))
        };

        (await Registrar().Handle(cmd, CancellationToken.None)).Error.Codigo.Should().Be(codigo);
        await _almacen.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Registro_ConIntegracionAcademicaValida_LaGuarda()
    {
        var cmd = Valido() with { Integracion = new IntegracionAcademicaDto("https://api.ucab.edu.ve/notas", FormatoDeNotas.Numerica, 0, 20) };

        var r = await Registrar().Handle(cmd, CancellationToken.None);

        r.Valor.Integracion!.UrlDeLaApi.Should().Be("https://api.ucab.edu.ve/notas");
    }

    [Fact]
    public void ValidadorDeRegistro_AcumulaLosFaltantes()
    {
        var errores = new RegistrarUniversidadAliadaValidator()
            .Validate(new RegistrarUniversidadAliadaCommand("", "", null!, null!, [], null!, null!, null)).Errors;

        errores.Select(e => e.PropertyName).Should().Contain(["Nombre", "Identificacion", "Convenio", "Documento", "Contacto", "DatosBancarios"]);
    }

    [Fact]
    public void ValidadorDeConfirmacion_ExigeCodigoYDatos()
    {
        new ConfirmarCambioDeDatosBancariosValidator().Validate(new ConfirmarCambioDeDatosBancariosCommand(Guid.NewGuid(), null!, ""))
            .Errors.Should().HaveCount(2);
    }

    // ── Renovar ───────────────────────────────────────────────────────────────

    private RenovarConvenioHandler Renovar() => new(_universidades, _almacen, _compensaciones, _actual, _reloj, _publisher);

    [Fact]
    public async Task Renovar_ConvenioODocumentoInvalidos_OUniversidadInexistente()
    {
        var doc = new DocumentoDto(Pdf, "c.pdf", "application/pdf");
        var convenio = new ConvenioDto("Convenio renovado", new DateOnly(2027, 1, 1), new DateOnly(2029, 1, 1));

        (await Renovar().Handle(new RenovarConvenioCommand(Guid.NewGuid(), convenio with { Fin = new DateOnly(2020, 1, 1) }, doc), CancellationToken.None))
            .Error.Should().Be(ConvenioErrors.FechasInvalidas);
        (await Renovar().Handle(new RenovarConvenioCommand(Guid.NewGuid(), convenio, doc with { Contenido = [1, 2, 3, 4, 5] }), CancellationToken.None))
            .Error.Should().Be(ConvenioErrors.DocumentoInvalido);
        (await Renovar().Handle(new RenovarConvenioCommand(Guid.NewGuid(), convenio, doc), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    [Fact]
    public async Task Renovar_ConvenioYaVencido_BorraElDocumentoGuardado()
    {
        var u = UniversidadAliadaTestsFabrica.Registrada();
        _universidades.ObtenerPorIdAsync(u.Id, Arg.Any<CancellationToken>()).Returns(u);

        var r = await Renovar().Handle(new RenovarConvenioCommand(u.Id,
            new ConvenioDto("Convenio ya vencido", new DateOnly(2024, 1, 1), new DateOnly(2025, 1, 1)),
            new DocumentoDto(Pdf, "c.pdf", "application/pdf")), CancellationToken.None);

        r.Error.Should().Be(ConvenioErrors.YaVencido);
        await _almacen.Received(1).EliminarAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // ── Carreras ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task AgregarCarrera_DatosInvalidosUniversidadInexistenteOCarreraRepetida()
    {
        var agregar = new AgregarCarreraAlConvenioHandler(_universidades, _periodos, _actual, _reloj, _publisher);
        var u = UniversidadAliadaTestsFabrica.Registrada();
        _universidades.ObtenerPorIdAsync(u.Id, Arg.Any<CancellationToken>()).Returns(u);

        (await agregar.Handle(new AgregarCarreraAlConvenioCommand(u.Id, new CarreraConCostoDto("D", Periodo, 1m)), CancellationToken.None))
            .Error.Should().Be(CarreraErrors.NombreInvalido);
        (await agregar.Handle(new AgregarCarreraAlConvenioCommand(Guid.NewGuid(), new CarreraConCostoDto("Civil", Periodo, 1m)), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
        (await agregar.Handle(new AgregarCarreraAlConvenioCommand(u.Id, new CarreraConCostoDto("Derecho", Periodo, 1m)), CancellationToken.None))
            .Error.Should().Be(CarreraErrors.Repetida);
    }

    [Fact]
    public async Task RetirarCarrera_ErrorDelDominio()
    {
        var u = UniversidadAliadaTestsFabrica.Registrada();
        _universidades.ObtenerPorIdAsync(u.Id, Arg.Any<CancellationToken>()).Returns(u);

        (await new RetirarCarreraDelConvenioHandler(_universidades, _actual, _reloj, _publisher)
            .Handle(new RetirarCarreraDelConvenioCommand(u.Id, Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(CarreraErrors.NoEncontrada);
    }

    // ── Datos bancarios ───────────────────────────────────────────────────────

    [Fact]
    public async Task DatosBancarios_UniversidadInexistenteODatosInvalidos()
    {
        var confirmar = new ConfirmarCambioDeDatosBancariosHandler(_universidades, _otp, _actual, _reloj, _publisher);

        (await new SolicitarCambioDeDatosBancariosHandler(_universidades, _otp, _actual)
            .Handle(new SolicitarCambioDeDatosBancariosCommand(Guid.NewGuid(), Banco()), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
        (await confirmar.Handle(new ConfirmarCambioDeDatosBancariosCommand(Guid.NewGuid(), Banco("1"), "123456"), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.DatosBancariosInvalidos);
        (await confirmar.Handle(new ConfirmarCambioDeDatosBancariosCommand(Guid.NewGuid(), Banco(), "123456"), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    [Fact]
    public async Task Confirmar_ComprobanteDeOtroProposito_LoRechazaElDominio()
    {
        var u = UniversidadAliadaTestsFabrica.Registrada();
        _universidades.ObtenerPorIdAsync(u.Id, Arg.Any<CancellationToken>()).Returns(u);
        _otp.ValidarAsync(default, default!, default!, default!, default)
            .ReturnsForAnyArgs(Result.Success(ComprobanteOtp.Crear("OtraOperacion", "h", Ahora)));

        (await new ConfirmarCambioDeDatosBancariosHandler(_universidades, _otp, _actual, _reloj, _publisher)
            .Handle(new ConfirmarCambioDeDatosBancariosCommand(u.Id, Banco("01340000000000009876"), null!), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.OtpRequerido);
    }

    [Fact]
    public void Huella_ToleraDatosSinNormalizar()
    {
        var id = Guid.NewGuid();
        HuellaDeDatosBancarios.De(id, new DatosBancariosDto(null!, TipoDeCuenta.Ahorro, null!, null!))
            .Should().Be(HuellaDeDatosBancarios.De(id, new DatosBancariosDto(null!, TipoDeCuenta.Ahorro, null!, null!)));
        HuellaDeDatosBancarios.De(id, new DatosBancariosDto(" Banesco ", TipoDeCuenta.Ahorro, "0134-0000-00-0000009876", " UCAB "))
            .Should().Be(HuellaDeDatosBancarios.De(id, new DatosBancariosDto("Banesco", TipoDeCuenta.Ahorro, "01340000000000009876", "UCAB")));
    }

    // ── Consultas y vencimiento ───────────────────────────────────────────────

    [Fact]
    public async Task Buscar_UniversidadSinConvenioVigente_ApareceVencidaYNoDisponible()
    {
        var u = UniversidadAliadaTestsFabrica.Registrada(fin: 2026);
        u.VencerSiCorresponde([], new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero));
        _universidades.BuscarAsync(null, Arg.Any<CancellationToken>()).Returns([u]);

        var r = await new BuscarUniversidadesAliadasHandler(_universidades, _reloj).Handle(new BuscarUniversidadesAliadasQuery(null), CancellationToken.None);

        r.Valor.Single().Should().Match<UniversidadResumenDto>(x => x.EstadoConvenio == "Vencido" && !x.Disponible);
    }

    [Fact]
    public async Task Vencimiento_UniversidadDesaparecidaOConvenioTodaviaVigente_NoCuenta()
    {
        var vigente = UniversidadAliadaTestsFabrica.Registrada(fin: 2028);
        var desaparecida = Guid.NewGuid();
        _universidades.ObtenerIdsConConvenioVencidoAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns([desaparecida, vigente.Id]);
        _universidades.ObtenerPorIdAsync(vigente.Id, Arg.Any<CancellationToken>()).Returns(vigente);
        _programas.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);

        (await new VencimientoDeConvenios(_universidades, _programas, _uow, _reloj, _publisher).VencerCumplidosAsync(CancellationToken.None))
            .Should().Be(0);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void UsuarioSistema_SinPersonaNi2FA()
    {
        IUsuarioActual sistema = UsuarioSistema.Instancia;

        sistema.UsuarioId.Should().Be(Guid.Empty);
        sistema.Rol.Should().Be("Sistema");
        sistema.Tiene2FA.Should().BeFalse();
    }

    [Fact]
    public async Task Compensaciones_SeEjecutanEnOrdenInverso_YUnaFallidaNoDetieneLasDemas()
    {
        var orden = new List<int>();
        var compensaciones = new Compensaciones();
        compensaciones.Agregar(_ => { orden.Add(1); return Task.CompletedTask; });
        compensaciones.Agregar(_ => throw new InvalidOperationException("falla"));
        compensaciones.Agregar(_ => { orden.Add(3); return Task.CompletedTask; });

        await compensaciones.EjecutarAsync(CancellationToken.None);
        await compensaciones.EjecutarAsync(CancellationToken.None);

        orden.Should().Equal(3, 1);
    }

    [Fact]
    public async Task CA305_RifDuplicadoAlGuardar_LaTransaccionSeRevierteYElDocumentoSeBorra()
    {
        // Spec "Registro fallido después de guardar el documento": TransaccionBehavior ejecuta la compensación.
        var compensaciones = new Compensaciones();
        var borrado = false;
        compensaciones.Agregar(_ => { borrado = true; return Task.CompletedTask; });
        var tx = Substitute.For<ITransaction>();
        _uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(
            new IdentificacionDuplicadaException("RIF repetido", error: UniversidadErrors.IdentificacionDuplicada(null))));
        var next = Substitute.For<RequestHandlerDelegate<Result<UniversidadDetalleDto>>>();
        next.Invoke().Returns(Result.Success<UniversidadDetalleDto>(null!));

        var r = await new TransaccionBehavior<RegistrarUniversidadAliadaCommand, Result<UniversidadDetalleDto>>(_uow, compensaciones)
            .Handle(Valido(), next, CancellationToken.None);

        r.Error.Codigo.Should().Be(UniversidadErrors.CodigoIdentificacionDuplicada);
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        borrado.Should().BeTrue();
    }

    [Fact]
    public async Task OperacionConfirmada_NoEjecutaLasCompensaciones()
    {
        var compensaciones = new Compensaciones();
        var borrado = false;
        compensaciones.Agregar(_ => { borrado = true; return Task.CompletedTask; });
        var next = Substitute.For<RequestHandlerDelegate<Result<UniversidadDetalleDto>>>();
        next.Invoke().Returns(Result.Success<UniversidadDetalleDto>(null!));

        await new TransaccionBehavior<RegistrarUniversidadAliadaCommand, Result<UniversidadDetalleDto>>(_uow, compensaciones)
            .Handle(Valido(), next, CancellationToken.None);

        borrado.Should().BeFalse();
    }
}
