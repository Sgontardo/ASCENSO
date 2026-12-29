using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Universidades;
using MediatR;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Programas.Application.Tests.Compromisos;

/// <summary>HU-37 tareas 3.1/3.3: cargar, consultar y descargar el compromiso; desembolsos y alerta (CA-37.1 a CA-37.5).</summary>
public class CompromisoHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 14, 0, 0, TimeSpan.Zero);
    private static readonly byte[] PdfFirmado = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A];
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00];

    private readonly ICompromisoRepository _compromisos = Substitute.For<ICompromisoRepository>();
    private readonly IBecarioRepository _becarios = Substitute.For<IBecarioRepository>();
    private readonly IConsultaEstadoBeca _becas = Substitute.For<IConsultaEstadoBeca>();
    private readonly IAlmacenDeDocumentos _almacen = Substitute.For<IAlmacenDeDocumentos>();
    private readonly ICompensaciones _compensaciones = Substitute.For<ICompensaciones>();
    private readonly IOfertaRepository _ofertas = Substitute.For<IOfertaRepository>();
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IGeneradorDeDocumentoDelCompromiso _documentos = Substitute.For<IGeneradorDeDocumentoDelCompromiso>();
    private readonly IUsuarioActual _becarioActual = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly Becario _becario;
    private readonly CompromisoDelBecario _compromiso;

    public CompromisoHandlersTests()
    {
        var usuario = Guid.NewGuid();
        _becarioActual.UsuarioId.Returns(usuario);
        _becarioActual.Rol.Returns(TiposDeUsuario.Becario);
        _reloj.Ahora.Returns(Ahora);
        _becario = Becario.Habilitar(usuario, usuario, "V-12345678", Guid.NewGuid(), Ahora).Valor;
        _compromiso = CompromisoDelBecario.Requerir(Guid.NewGuid(), _becario.Id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Me comprometo a cumplir las condiciones.", 15, Ahora).Valor;
        _compromiso.LimpiarEventos();
        _becarios.ObtenerPorUsuarioAsync(usuario, Arg.Any<CancellationToken>()).Returns(_becario);
        _compromisos.ObtenerPorBecaAsync(_compromiso.BecaId, Arg.Any<CancellationToken>()).Returns(_compromiso);
        _becas.EstaOtorgadaAsync(_compromiso.BecaId, Arg.Any<CancellationToken>()).Returns(true);
        _almacen.GuardarAsync(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(c => ReferenciaDeArchivo.Crear(c.ArgAt<string>(1), "application/pdf", 6).Valor);
    }

    private CargarCompromisoHandler Cargar() => new(_compromisos, _becarios, _becas, _almacen, _compensaciones, _becarioActual, _reloj, _publisher);

    private Task<Result<CargaDelCompromisoDto>> CargarAsync(byte[] contenido, string tipo = "application/pdf", Guid? beca = null)
        => Cargar().Handle(new CargarCompromisoCommand(beca ?? _compromiso.BecaId, contenido, tipo), CancellationToken.None);

    [Fact]
    public async Task CA371_CargaValida_EnRevision_GuardadoYPublicado()
    {
        var r = await CargarAsync(PdfFirmado);

        r.EsExito.Should().BeTrue();
        (r.Valor.NumeroDeVersion, r.Valor.Estado).Should().Be((1, "EnRevision"));
        _compromiso.Estado.Should().Be(EstadoCompromiso.EnRevision);
        await _almacen.Received(1).GuardarAsync(PdfFirmado, Arg.Is<string>(s => s.StartsWith($"compromisos/{_compromiso.BecaId}/v1-") && s.EndsWith(".pdf")),
            "application/pdf", Arg.Any<CancellationToken>());
        _compensaciones.Received(1).Agregar(Arg.Any<Func<CancellationToken, Task>>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CompromisoCargado>(o, _ => true)), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    public async Task ImagenesFirmadas_SeAceptan(string tipo)
        => (await CargarAsync(tipo == "image/png" ? Png : Jpg, tipo)).EsExito.Should().BeTrue();

    [Fact]
    public async Task FA1_ArchivoInvalido_NoGuarda()
    {
        (await CargarAsync([0x00, 0x01, 0x02, 0x03, 0x04])).Error.Should().Be(CompromisoErrors.ArchivoInvalido);   // dice PDF y no lo es
        (await CargarAsync(Png, "application/pdf")).Error.Should().Be(CompromisoErrors.ArchivoInvalido);
        (await CargarAsync(PdfFirmado, "application/msword")).Error.Should().Be(CompromisoErrors.ArchivoInvalido);
        (await CargarAsync([])).Error.Should().Be(CompromisoErrors.ArchivoInvalido);
        await _almacen.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task FA4_EnRevision_NoCargaOtra_NiGuardaArchivo()
    {
        await CargarAsync(PdfFirmado);
        _almacen.ClearReceivedCalls();

        (await CargarAsync(PdfFirmado)).Error.Should().Be(CompromisoErrors.EnRevision);
        await _almacen.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task CA375_SinCompromiso_OAjeno_OSinBecario_NoEncontrado()
    {
        (await CargarAsync(PdfFirmado, beca: Guid.NewGuid())).Error.Should().Be(CompromisoErrors.NoEncontrado);

        _becarioActual.UsuarioId.Returns(Guid.NewGuid());
        (await CargarAsync(PdfFirmado)).Error.Should().Be(CompromisoErrors.NoEncontrado);

        var otro = Becario.Habilitar(Guid.NewGuid(), Guid.NewGuid(), "V-1", Guid.NewGuid(), Ahora).Valor;
        _becarios.ObtenerPorUsuarioAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(otro);
        (await CargarAsync(PdfFirmado)).Error.Should().Be(CompromisoErrors.NoEncontrado);
    }

    [Fact]
    public async Task BecaNoOtorgada_NoCarga()
    {
        _becas.EstaOtorgadaAsync(_compromiso.BecaId, Arg.Any<CancellationToken>()).Returns(false);

        (await CargarAsync(PdfFirmado)).Error.Should().Be(CompromisoErrors.BecaNoOtorgada);
    }

    [Fact]
    public async Task FallaAlGuardar_EsErrorYNoCambiaElEstado()
    {
        _almacen.GuardarAsync(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("Firebase"));

        (await CargarAsync(PdfFirmado)).Error.Should().Be(CompromisoErrors.ArchivoNoGuardado);
        _compromiso.Estado.Should().Be(EstadoCompromiso.Pendiente);
    }

    [Fact]
    public async Task MiCompromiso_ConVersiones_YAjeno404()
    {
        await CargarAsync(PdfFirmado);

        var r = await new MiCompromisoHandler(_compromisos, _becarios, _becarioActual).Handle(new MiCompromisoQuery(_compromiso.BecaId), CancellationToken.None);

        (r.Valor.Estado, r.Valor.HabilitaDesembolsos, r.Valor.FechaLimiteDeEntrega).Should().Be(("EnRevision", false, _compromiso.FechaLimiteDeEntrega));
        r.Valor.Versiones.Single().Numero.Should().Be(1);
        r.Valor.MotivoDelUltimoRechazo.Should().BeNull();
        (await new MiCompromisoHandler(_compromisos, _becarios, _becarioActual).Handle(new MiCompromisoQuery(Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(CompromisoErrors.NoEncontrado);
    }

    [Fact]
    public async Task Documento_ConObligacionesYDatosDeLaBeca()
    {
        var oferta = OfertaDeBeca.Emitir(_compromiso.OfertaId,
            new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), _compromiso.ProgramaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OrigenDeOferta.Ranking),
            TipoCobertura.Total, 1_200m, Dinero.Crear(1_200m).Valor, 4, [], true, 10,
            ReferenciaDeArchivo.Crear("cartas/x.pdf", "application/pdf", 10).Valor, Guid.NewGuid(), Ahora).Valor;
        _ofertas.ObtenerPorIdAsync(_compromiso.OfertaId, Arg.Any<CancellationToken>()).Returns(oferta);
        _documentos.Generar(Arg.Any<DatosDelDocumentoDelCompromiso>()).Returns([1, 2, 3]);
        var handler = new DocumentoDelCompromisoHandler(_compromisos, _becarios, _ofertas, _programas, _documentos, _becarioActual);

        var r = await handler.Handle(new DocumentoDelCompromisoQuery(_compromiso.BecaId), CancellationToken.None);

        r.Valor.Should().Equal(1, 2, 3);
        _documentos.Received(1).Generar(Arg.Is<DatosDelDocumentoDelCompromiso>(d => d.TextoDeObligaciones.StartsWith("Me comprometo")
            && d.Identificacion == "V-12345678" && d.MontoPorPeriodo == 1_200m && d.DuracionEnPeriodos == 4 && d.Programa == "—"));
        (await handler.Handle(new DocumentoDelCompromisoQuery(Guid.NewGuid()), CancellationToken.None)).Error.Should().Be(CompromisoErrors.NoEncontrado);
    }

    [Fact]
    public async Task Documento_SinOferta_UsaElNombreDelPrograma()
    {
        var programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(), Cupo.Crear(1).Valor,
            DuracionEnPeriodos.Crear(1).Valor, false, true, Guid.NewGuid(), [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1m).Valor)], Ahora).Valor;
        _programas.ObtenerPorIdAsync(_compromiso.ProgramaId, Arg.Any<CancellationToken>()).Returns(programa);
        _documentos.Generar(Arg.Any<DatosDelDocumentoDelCompromiso>()).Returns([9]);

        await new DocumentoDelCompromisoHandler(_compromisos, _becarios, _ofertas, _programas, _documentos, _becarioActual)
            .Handle(new DocumentoDelCompromisoQuery(_compromiso.BecaId), CancellationToken.None);

        _documentos.Received(1).Generar(Arg.Is<DatosDelDocumentoDelCompromiso>(d => d.Programa == "Beca Excelencia" && d.MontoPorPeriodo == 0m && d.DuracionEnPeriodos == 0));
    }

    [Fact]
    public async Task CA373_HabilitaDesembolsos_SoloAprobado_OSinCompromiso()
    {
        var handler = new HabilitaDesembolsosHandler(_ofertas, _compromisos);
        var becaExenta = Guid.NewGuid();
        _ofertas.ObtenerExigenciaDeCompromisoAsync(_compromiso.BecaId, Arg.Any<CancellationToken>()).Returns(true);
        _ofertas.ObtenerExigenciaDeCompromisoAsync(becaExenta, Arg.Any<CancellationToken>()).Returns(false);

        (await handler.Handle(new HabilitaDesembolsosQuery(_compromiso.BecaId), CancellationToken.None)).Valor.HabilitaDesembolsos.Should().BeFalse();
        (await handler.Handle(new HabilitaDesembolsosQuery(becaExenta), CancellationToken.None)).Valor.HabilitaDesembolsos.Should().BeTrue();
        typeof(CompromisoDelBecario).GetProperty(nameof(CompromisoDelBecario.Estado))!.SetValue(_compromiso, EstadoCompromiso.Aprobado);
        (await handler.Handle(new HabilitaDesembolsosQuery(_compromiso.BecaId), CancellationToken.None)).Valor.HabilitaDesembolsos.Should().BeTrue();
    }

    [Fact]
    public async Task CA374_AlertaDiaria_UnaVezPorCompromiso()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);
        var vencido = CompromisoDelBecario.Requerir(Guid.NewGuid(), _becario.Id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "texto", 1, Ahora.AddDays(-10)).Valor;
        _compromisos.ObtenerIdsPorAlertarAsync(Ahora, Arg.Any<CancellationToken>()).Returns([vencido.Id, _compromiso.Id, Guid.NewGuid()]);
        _compromisos.ObtenerPorIdAsync(vencido.Id, Arg.Any<CancellationToken>()).Returns(vencido);
        _compromisos.ObtenerPorIdAsync(_compromiso.Id, Arg.Any<CancellationToken>()).Returns(_compromiso);
        _becas.EstaOtorgadaAsync(vencido.BecaId, Arg.Any<CancellationToken>()).Returns(true);
        var servicio = new AlertaDeCompromisosVencidos(_compromisos, uow, _reloj, _publisher, _becas);

        (await servicio.AlertarAsync(CancellationToken.None)).Should().Be(1);

        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CompromisoNoEntregadoATiempo>(o, n => n.ActorRol == UsuarioSistema.Rol)), Arg.Any<CancellationToken>());
        await tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(typeof(CargarCompromisoCommand))]
    [InlineData(typeof(MiCompromisoQuery))]
    [InlineData(typeof(DocumentoDelCompromisoQuery))]
    public void Compromiso_ConsultaOCarga_SoloPermiteAlBecario(Type tipo)
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(tipo, typeof(RequiereTipoDeUsuarioAttribute))!;
        requisito.Permite(TiposDeUsuario.Becario).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeFalse();
        requisito.Requiere2FA.Should().BeFalse();
    }

    [Fact]
    public void HabilitaDesembolsos_ServicioFinanzasYDireccion()
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(typeof(HabilitaDesembolsosQuery), typeof(RequiereTipoDeUsuarioAttribute))!;
        requisito.Permite(TiposDeUsuario.Integracion).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.AdministradorFinanciero).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Becario).Should().BeFalse();
    }

    [Fact]
    public async Task Bitacora_CargadoYNoEntregado()
    {
        var bitacora = Substitute.For<IBitacora>();
        await new CompromisoCargadoBitacoraHandler(bitacora).Handle(new DomainEventNotification<CompromisoCargado>(new CompromisoCargado(_compromiso.Id,
            _compromiso.BecaId, _becario.Id, Guid.NewGuid(), Guid.NewGuid(), 1, "compromisos/x.pdf", Ahora), Guid.NewGuid(), "Becario", "x"), default);
        await new CompromisoNoEntregadoATiempoBitacoraHandler(bitacora).Handle(new DomainEventNotification<CompromisoNoEntregadoATiempo>(
            new CompromisoNoEntregadoATiempo(_compromiso.Id, _compromiso.BecaId, _becario.Id, Guid.NewGuid(), Guid.NewGuid(), Ahora, Ahora), Guid.Empty, "Sistema", "x"), default);

        bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().Select(e => (e.Evento, e.AgregadoId)).Should()
            .Equal((nameof(CompromisoCargado), _compromiso.Id), (nameof(CompromisoNoEntregadoATiempo), _compromiso.Id));
    }
}
