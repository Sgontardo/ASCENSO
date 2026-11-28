using System.Text;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Domain.Universidades.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Universidades;

/// <summary>
/// HU-30 tareas 3.1 a 3.5: registro, renovación, carreras, vencimiento, datos bancarios con OTP, consultas y
/// autorización (CA-30.1 a CA-30.5, FA-1 a FA-5, RN-11, RN-12).
/// </summary>
public class UniversidadesHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo = Guid.NewGuid();
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 contenido del convenio");

    private readonly IUniversidadAliadaRepository _universidades = Substitute.For<IUniversidadAliadaRepository>();
    private readonly IAlmacenDeDocumentos _almacen = Substitute.For<IAlmacenDeDocumentos>();
    private readonly IPeriodoAcademicoReader _periodos = Substitute.For<IPeriodoAcademicoReader>();
    private readonly ICompensaciones _compensaciones = Substitute.For<ICompensaciones>();
    private readonly IServicioOtp _otp = Substitute.For<IServicioOtp>();
    private readonly IProgramasQueUsanUniversidad _programas = Substitute.For<IProgramasQueUsanUniversidad>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IUsuarioActual _direccion = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public UniversidadesHandlersTests()
    {
        _direccion.UsuarioId.Returns(Guid.NewGuid());
        _direccion.Rol.Returns(TiposDeUsuario.Direccion);
        _direccion.Tiene2FA.Returns(true);
        _reloj.Ahora.Returns(Ahora);
        _periodos.ExisteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        _almacen.GuardarAsync(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => ReferenciaDeArchivo.Crear($"convenios/{ci.ArgAt<string>(1)}", ci.ArgAt<string>(2), ci.ArgAt<byte[]>(0).Length).Valor);
        _uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<ITransaction>());
    }

    private static DocumentoDto Documento(byte[]? contenido = null, string mime = "application/pdf")
        => new(contenido ?? Pdf, "convenio.pdf", mime);

    private static DatosBancariosDto Banco(string cuenta = "01050123450000001234")
        => new("Banco Mercantil", TipoDeCuenta.Corriente, cuenta, "UCAB");

    private static RegistrarUniversidadAliadaCommand Comando(
        string rif = "J-00012345-0", int fin = 2028, DocumentoDto? documento = null, params CarreraConCostoDto[] carreras)
        => new("Universidad Católica Andrés Bello", rif,
            new ConvenioDto("Convenio marco de becas", new DateOnly(2026, 1, 1), new DateOnly(fin, 12, 31)),
            documento ?? Documento(),
            carreras.Length > 0 ? carreras : [new("Ingeniería Informática", Periodo, 1_200m), new("Derecho", Periodo, 1_200m)],
            new ContactoDesignadoDto("María Gómez", "Coordinadora de becas", "becas@ucab.edu.ve", "0212-4074444"),
            Banco(),
            null);

    private RegistrarUniversidadAliadaHandler Registrar() => new(_universidades, _almacen, _periodos, _compensaciones, _direccion, _reloj, _publisher);

    private UniversidadAliada Existente(int fin = 2028)
    {
        var u = UniversidadAliadaTestsFabrica.Registrada(fin);
        _universidades.ObtenerPorIdAsync(u.Id, Arg.Any<CancellationToken>()).Returns(u);
        return u;
    }

    // ── Registro (CA-30.1, CA-30.2, CA-30.5, FA-1, FA-2) ──────────────────────

    [Fact]
    public async Task CA301_CA305_Registro_GuardaElDocumentoRegistraYPublica()
    {
        var r = await Registrar().Handle(Comando(), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Disponible.Should().BeTrue();
        r.Valor.Carreras.Should().HaveCount(2);
        r.Valor.Convenios.Single().Documento.Should().StartWith("convenios/");
        r.Valor.DatosBancarios.CuentaEnmascarada.Should().Be("****1234");
        await _almacen.Received(1).GuardarAsync(Pdf, Arg.Any<string>(), "application/pdf", Arg.Any<CancellationToken>());
        await _universidades.Received(1).AgregarAsync(Arg.Any<UniversidadAliada>(), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<UniversidadAliadaRegistrada>(o, n => n.DomainEvent.UniversidadId == r.Valor.Id)), Arg.Any<CancellationToken>());
        _compensaciones.Received(1).Agregar(Arg.Any<Func<CancellationToken, Task>>());
    }

    [Fact]
    public async Task CA302_FA1_RifDuplicado_OfreceLaExistente_SinGuardarElDocumento()
    {
        var existente = Existente();
        _universidades.ObtenerPorIdentificacionAsync("J000123450", Arg.Any<CancellationToken>()).Returns(existente);

        var r = await Registrar().Handle(Comando("j000123450"), CancellationToken.None);

        r.Error.Codigo.Should().Be(UniversidadErrors.CodigoIdentificacionDuplicada);
        r.Error.Detalles.Should().ContainSingle(d => d.Elemento == existente.Id.ToString());
        await _almacen.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task ArchivoQueNoEsPdf_SeRechazaSinGuardarlo()
    {
        var r = await Registrar().Handle(Comando(documento: Documento(Encoding.ASCII.GetBytes("PNG..."))), CancellationToken.None);

        r.Error.Should().Be(ConvenioErrors.DocumentoInvalido);
        await _almacen.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task PeriodoInexistente_SeRechaza()
    {
        _periodos.ExisteAsync(Periodo, Arg.Any<CancellationToken>()).Returns(false);

        (await Registrar().Handle(Comando(), CancellationToken.None)).Error.Should().Be(ProgramaErrors.PeriodoInexistente);
    }

    [Fact]
    public async Task CA303_SinCarreras_SeRechazaYNoQuedaDocumento()
    {
        var cmd = Comando() with { Carreras = [] };

        (await Registrar().Handle(cmd, CancellationToken.None)).Error.Should().Be(ConvenioErrors.SinCarreras);
        await _almacen.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task RI301_ConvenioYaVencido_DespuesDeGuardarElDocumento_LoBorra()
    {
        var cmd = Comando() with { Convenio = new ConvenioDto("Convenio marco de becas", new DateOnly(2024, 1, 1), new DateOnly(2025, 12, 31)) };
        var r = await Registrar().Handle(cmd, CancellationToken.None);

        r.Error.Should().Be(ConvenioErrors.YaVencido);
        await _almacen.Received(1).EliminarAsync(Arg.Is<string>(s => s.StartsWith("convenios/")), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("V-12345678", "Universidad.IdentificacionInvalida")]
    public async Task FA2_DatosInvalidos_ConElCodigoDelVO(string rif, string codigo)
    {
        (await Registrar().Handle(Comando(rif), CancellationToken.None)).Error.Codigo.Should().Be(codigo);
    }

    [Fact]
    public async Task FA2_CostoCero_SeRechaza()
    {
        (await Registrar().Handle(Comando(carreras: new CarreraConCostoDto("Derecho", Periodo, 0m)), CancellationToken.None))
            .Error.Should().Be(CostoErrors.MontoInvalido);
    }

    // ── Renovar y carreras (FA-3, FA-4) ───────────────────────────────────────

    [Fact]
    public async Task FA3_Renovar_GuardaElDocumentoYPublicaConvenioRenovado()
    {
        var u = Existente();
        var r = await new RenovarConvenioHandler(_universidades, _almacen, _compensaciones, _direccion, _reloj, _publisher).Handle(
            new RenovarConvenioCommand(u.Id, new ConvenioDto("Convenio renovado 2027", new DateOnly(2027, 1, 1), new DateOnly(2030, 12, 31)), Documento()),
            CancellationToken.None);

        r.EsExito.Should().BeTrue();
        u.Convenios.Should().HaveCount(2);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<ConvenioRenovado>(o, n => n.DomainEvent.UniversidadId == u.Id)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UniversidadInexistente_NoEncontrada()
    {
        (await new RetirarCarreraDelConvenioHandler(_universidades, _direccion, _reloj, _publisher)
            .Handle(new RetirarCarreraDelConvenioCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    [Fact]
    public async Task FA4_AgregarYRetirarCarrera()
    {
        var u = Existente();
        var agregar = new AgregarCarreraAlConvenioHandler(_universidades, _periodos, _direccion, _reloj, _publisher);

        (await agregar.Handle(new AgregarCarreraAlConvenioCommand(u.Id, new CarreraConCostoDto("Ingeniería Civil", Periodo, 1_500m)), CancellationToken.None))
            .EsExito.Should().BeTrue();
        var civil = u.CarrerasActivas.Single(c => c.Nombre.Valor == "Ingeniería Civil");

        (await new RetirarCarreraDelConvenioHandler(_universidades, _direccion, _reloj, _publisher)
            .Handle(new RetirarCarreraDelConvenioCommand(u.Id, civil.Id), CancellationToken.None)).EsExito.Should().BeTrue();

        u.CarrerasActivas.Should().NotContain(c => c.Id == civil.Id);
    }

    [Fact]
    public async Task FA4_AgregarCarreraConPeriodoInexistente_SeRechaza()
    {
        var u = Existente();
        _periodos.ExisteAsync(Periodo, Arg.Any<CancellationToken>()).Returns(false);

        (await new AgregarCarreraAlConvenioHandler(_universidades, _periodos, _direccion, _reloj, _publisher)
            .Handle(new AgregarCarreraAlConvenioCommand(u.Id, new CarreraConCostoDto("Civil", Periodo, 1m)), CancellationToken.None))
            .Error.Should().Be(ProgramaErrors.PeriodoInexistente);
    }

    // ── Vencimiento (CA-30.4) ─────────────────────────────────────────────────

    [Fact]
    public async Task CA304_Vencimiento_UnaTransaccionPorUniversidad_ConLosProgramas()
    {
        var u = Existente(fin: 2026);
        var programas = new[] { Guid.NewGuid() };
        var enero = new DateTimeOffset(2027, 1, 1, 4, 5, 0, TimeSpan.Zero);
        _reloj.Ahora.Returns(enero);
        _universidades.ObtenerIdsConConvenioVencidoAsync(new DateOnly(2027, 1, 1), Arg.Any<CancellationToken>()).Returns([u.Id]);
        _programas.ObtenerAsync(u.Id, Arg.Any<CancellationToken>()).Returns(programas);

        var vencidas = await new VencimientoDeConvenios(_universidades, _programas, _uow, _reloj, _publisher).VencerCumplidosAsync(CancellationToken.None);

        vencidas.Should().Be(1);
        u.ConvenioVigente.Should().BeNull();
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<ConvenioVencido>(o,
            n => n.DomainEvent.ProgramaIds.SequenceEqual(programas) && n.ActorRol == "Sistema")), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Datos bancarios con OTP (RN-11) ───────────────────────────────────────

    [Fact]
    public async Task RN11_Solicitar_EmiteElCodigoConLaHuellaDeLosDatos()
    {
        var u = Existente();
        _otp.EmitirAsync(_direccion.UsuarioId, UniversidadAliada.PropositoCambioDeDatosBancarios, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new EmisionDeOtp(Ahora.AddMinutes(5))));

        var r = await new SolicitarCambioDeDatosBancariosHandler(_universidades, _otp, _direccion)
            .Handle(new SolicitarCambioDeDatosBancariosCommand(u.Id, Banco("01340000000000009876")), CancellationToken.None);

        r.Valor.VenceEn.Should().Be(Ahora.AddMinutes(5));
        await _otp.Received(1).EmitirAsync(_direccion.UsuarioId, UniversidadAliada.PropositoCambioDeDatosBancarios,
            HuellaDeDatosBancarios.De(u.Id, Banco("01340000000000009876")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RN11_Solicitar_DatosInvalidos_NoEmite()
    {
        var u = Existente();

        (await new SolicitarCambioDeDatosBancariosHandler(_universidades, _otp, _direccion)
            .Handle(new SolicitarCambioDeDatosBancariosCommand(u.Id, Banco("123")), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.DatosBancariosInvalidos);
        await _otp.DidNotReceiveWithAnyArgs().EmitirAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task RN11_Confirmar_ConCodigoValido_Cambia()
    {
        var u = Existente();
        var nuevos = Banco("01340000000000009876");
        var huella = HuellaDeDatosBancarios.De(u.Id, nuevos);
        _otp.ValidarAsync(_direccion.UsuarioId, UniversidadAliada.PropositoCambioDeDatosBancarios, huella, "123456", Arg.Any<CancellationToken>())
            .Returns(Result.Success(ComprobanteOtp.Crear(UniversidadAliada.PropositoCambioDeDatosBancarios, huella, Ahora)));

        var r = await new ConfirmarCambioDeDatosBancariosHandler(_universidades, _otp, _direccion, _reloj, _publisher)
            .Handle(new ConfirmarCambioDeDatosBancariosCommand(u.Id, nuevos, "123456"), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        u.DatosBancarios.CuentaEnmascarada.Should().Be("****9876");
    }

    [Fact]
    public async Task RN11_Confirmar_CodigoRechazado_NoCambia()
    {
        var u = Existente();
        _otp.ValidarAsync(default, default!, default!, default!, default).ReturnsForAnyArgs(Result.Failure<ComprobanteOtp>(OtpErrors.Incorrecto));

        var r = await new ConfirmarCambioDeDatosBancariosHandler(_universidades, _otp, _direccion, _reloj, _publisher)
            .Handle(new ConfirmarCambioDeDatosBancariosCommand(u.Id, Banco("01340000000000009876"), "000000"), CancellationToken.None);

        r.Error.Should().Be(OtpErrors.Incorrecto);
        u.DatosBancarios.CuentaEnmascarada.Should().Be("****1234");
    }

    [Fact]
    public void Huella_CambiaSiCambianLosDatos()
    {
        var id = Guid.NewGuid();

        HuellaDeDatosBancarios.De(id, Banco("01340000000000009876")).Should().NotBe(HuellaDeDatosBancarios.De(id, Banco("01340000000000009877")));
        HuellaDeDatosBancarios.De(id, Banco()).Should().Be(HuellaDeDatosBancarios.De(id, Banco()));
    }

    // ── Consultas ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Detalle_CuentaEnmascarada_YNoEncontrada()
    {
        var u = Existente();

        var r = await new ObtenerUniversidadAliadaHandler(_universidades, _reloj).Handle(new ObtenerUniversidadAliadaQuery(u.Id), CancellationToken.None);

        r.Valor.DatosBancarios.CuentaEnmascarada.Should().Be("****1234");
        r.Valor.Identificacion.Should().Be("J-00012345-0");
        (await new ObtenerUniversidadAliadaHandler(_universidades, _reloj).Handle(new ObtenerUniversidadAliadaQuery(Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    [Fact]
    public async Task Buscar_DevuelveResumenConDisponibilidad()
    {
        var u = Existente();
        _universidades.BuscarAsync("catolica", Arg.Any<CancellationToken>()).Returns([u]);

        var r = await new BuscarUniversidadesAliadasHandler(_universidades, _reloj).Handle(new BuscarUniversidadesAliadasQuery("catolica"), CancellationToken.None);

        r.Valor.Should().ContainSingle(x => x.Id == u.Id && x.Disponible && x.EstadoConvenio == "Vigente");
    }

    [Fact]
    public async Task Area1_UniversidadesVigentesYSusCarreras()
    {
        var lector = Substitute.For<IUniversidadesElegiblesReader>();
        var uId = Guid.NewGuid();
        var carrera = Guid.NewGuid();
        lector.ObtenerAsync(Arg.Any<CancellationToken>()).Returns([new UniversidadConConvenioVigente(uId, "UCAB", [new CarreraDelConvenioDto(carrera, "Derecho")])]);

        var vigentes = await new UniversidadesConConvenioVigenteHandler(lector).Handle(new UniversidadesConConvenioVigenteQuery(), CancellationToken.None);
        var carreras = await new CarrerasDeUniversidadHandler(lector).Handle(new CarrerasDeUniversidadQuery(uId), CancellationToken.None);
        var noExiste = await new CarrerasDeUniversidadHandler(lector).Handle(new CarrerasDeUniversidadQuery(Guid.NewGuid()), CancellationToken.None);

        vigentes.Valor.Should().ContainSingle(v => v.Id == uId && v.Nombre == "UCAB" && v.EstadoConvenio == "Vigente");
        carreras.Valor.Should().ContainSingle(c => c.Id == carrera && c.Nombre == "Derecho");
        noExiste.Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    // ── Autorización (RN-12) ──────────────────────────────────────────────────

    public static TheoryData<Type> ComandosDeEscritura => new()
    {
        typeof(RegistrarUniversidadAliadaCommand), typeof(RenovarConvenioCommand), typeof(AgregarCarreraAlConvenioCommand),
        typeof(RetirarCarreraDelConvenioCommand), typeof(SolicitarCambioDeDatosBancariosCommand), typeof(ConfirmarCambioDeDatosBancariosCommand)
    };

    [Theory]
    [MemberData(nameof(ComandosDeEscritura))]
    public void RN12_SoloLaDireccionCon2FAEscribe(Type comando)
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(comando, typeof(RequiereTipoDeUsuarioAttribute))!;

        requisito.Permite(TiposDeUsuario.Direccion).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeFalse();
        requisito.Permite(TiposDeUsuario.AdministradorFinanciero).Should().BeFalse();
        requisito.Requiere2FA.Should().BeTrue();
    }

    [Fact]
    public async Task ConsultasDelArea1_AceptanElRolDeIntegracionSin2FA()
    {
        var servicio = Substitute.For<IUsuarioActual>();
        servicio.Rol.Returns(TiposDeUsuario.Integracion);
        servicio.Tiene2FA.Returns(false);
        var next = Substitute.For<RequestHandlerDelegate<Result<IReadOnlyList<UniversidadConConvenioVigenteDto>>>>();
        next.Invoke().Returns(Result.Success<IReadOnlyList<UniversidadConConvenioVigenteDto>>([]));

        var r = await new AutorizacionBehavior<UniversidadesConConvenioVigenteQuery, Result<IReadOnlyList<UniversidadConConvenioVigenteDto>>>(servicio)
            .Handle(new UniversidadesConConvenioVigenteQuery(), next, CancellationToken.None);

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task RolDeIntegracion_NoEscribe()
    {
        var servicio = Substitute.For<IUsuarioActual>();
        servicio.Rol.Returns(TiposDeUsuario.Integracion);
        var next = Substitute.For<RequestHandlerDelegate<Result<UniversidadDetalleDto>>>();

        var r = await new AutorizacionBehavior<RegistrarUniversidadAliadaCommand, Result<UniversidadDetalleDto>>(servicio)
            .Handle(Comando(), next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }
}
