using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Universidades;
using MediatR;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Programas.Application.Tests.Ofertas;

/// <summary>HU-34 tarea 3.1: emitir una oferta (CA-34.1 a CA-34.7, FA-1 a FA-4).</summary>
public class EmitirOfertaHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly IPostulacionesSeleccionadasReader _seleccionadas = Substitute.For<IPostulacionesSeleccionadasReader>();
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IOfertaRepository _ofertas = Substitute.For<IOfertaRepository>();
    private readonly IBecasVigentesReader _becas = Substitute.For<IBecasVigentesReader>();
    private readonly IUniversidadAliadaRepository _universidades = Substitute.For<IUniversidadAliadaRepository>();
    private readonly IGeneradorDeCartaDeOtorgamiento _cartas = Substitute.For<IGeneradorDeCartaDeOtorgamiento>();
    private readonly IAlmacenDeDocumentos _almacen = Substitute.For<IAlmacenDeDocumentos>();
    private readonly ICompensaciones _compensaciones = Substitute.For<ICompensaciones>();
    private readonly IUsuarioActual _coordinador = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();

    private readonly UniversidadAliada _universidad = Universidades.UniversidadAliadaTestsFabrica.Registrada();
    private ProgramaDeBeca _programa = null!;
    private PostulacionSeleccionada _seleccionada = null!;

    public EmitirOfertaHandlerTests()
    {
        _reloj.Ahora.Returns(Ahora);
        _coordinador.Rol.Returns(TiposDeUsuario.Coordinador);
        Preparar(Cobertura.Parcial(50).Valor, 5_000m);
        _cartas.Generar(Arg.Any<DatosDeLaCarta>()).Returns([0x25, 0x50, 0x44, 0x46]);
        _almacen.GuardarAsync(Arg.Any<byte[]>(), Arg.Any<string>(), "application/pdf", Arg.Any<CancellationToken>())
            .Returns(c => ReferenciaDeArchivo.Crear(c.ArgAt<string>(1), "application/pdf", 4).Valor);
    }

    private void Preparar(Cobertura cobertura, decimal presupuesto, int cupo = 3, bool permiteAcumulacion = false)
    {
        var coordinadorId = Guid.NewGuid();
        _coordinador.UsuarioId.Returns(coordinadorId);
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), cobertura,
            Cupo.Crear(cupo).Valor, DuracionEnPeriodos.Crear(4).Valor, permiteAcumulacion, true, coordinadorId,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(presupuesto).Valor)], Ahora).Valor;
        var configuracion = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [UniversidadElegible.Crear(_universidad.Id, [_universidad.CarrerasActivas.First().Id]).Valor],
            [CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Numero, 15m, null, true, Consecuencia.Suspension, true).Valor],
            ReglasDeRenovacion.Crear(14m, 30, false).Valor,
            PlazosDelPrograma.Crear(10, 15, 180, 20, 5).Valor,
            "Me comprometo a cumplir las condiciones."), exigeCompromiso: true).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(_programa, configuracion);
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(_programa, EstadoPrograma.Vigente);
        _programa.LimpiarEventos();

        var derecho = _universidad.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho");
        var periodo = _universidad.Costos.Single(c => c.CarreraId == derecho.Id).PeriodoAcademicoId;
        _seleccionada = new PostulacionSeleccionada(Guid.NewGuid(), Guid.NewGuid(), _programa.Id, Guid.NewGuid(), "Ana Pérez", "V-12345678",
            _universidad.Id, derecho.Id, periodo, OrigenDeOferta.Ranking, false);
        _seleccionadas.ObtenerAsync(_seleccionada.PostulacionId, Arg.Any<CancellationToken>()).Returns(_seleccionada);
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _universidades.ObtenerPorIdAsync(_universidad.Id, Arg.Any<CancellationToken>()).Returns(_universidad);
        _universidades.ObtenerParaCostoAsync(_universidad.Id, Arg.Any<CancellationToken>()).Returns(_universidad);
        _becas.DelPostulanteAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    private EmitirOfertaHandler Handler() => new(_seleccionadas, _programas, _ofertas, _becas, _universidades, _cartas, _almacen,
        _compensaciones, _coordinador, _reloj, _publisher);

    private Task<Result<EmisionDeOfertaDto>> Emitir(Guid? postulacion = null)
        => Handler().Handle(new EmitirOfertaCommand(_programa.Id, postulacion ?? _seleccionada.PostulacionId), CancellationToken.None);

    [Fact]
    public async Task CA341_EmisionValida_Monto600_ComprometidoSube_YSaleDeLaBandeja()
    {
        var r = await Emitir();

        r.EsExito.Should().BeTrue();
        r.Valor.Emitida.Should().BeTrue();
        r.Valor.MontoPorPeriodo.Should().Be(600m);
        r.Valor.FechaLimiteDeRespuesta.Should().Be(new DateTimeOffset(2026, 12, 8, 23, 59, 59, TimeSpan.FromHours(-4)));
        _programa.Comprometido.Valor.Should().Be(600m);
        _programa.CupoDisponible.Should().Be(2);
        await _ofertas.Received(1).AgregarAsync(Arg.Is<OfertaDeBeca>(o => o.Id == r.Valor.OfertaId && o.MontoPorPeriodo.Valor == 600m
            && o.ReservaId == _programa.Reservas.Single().Id && o.Condiciones.Single().Contains("Promedio mínimo")), Arg.Any<CancellationToken>());
        await _seleccionadas.Received(1).RetirarDeLaBandejaAsync(_seleccionada.PostulacionId, Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<OfertaEmitida>(o, n => n.DomainEvent.MontoPorPeriodo == 600m)), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<PresupuestoReservado>(o, _ => true)), Arg.Any<CancellationToken>());
        _compensaciones.Received(1).Agregar(Arg.Any<Func<CancellationToken, Task>>());
    }

    [Fact]
    public async Task CA342_LaCartaLlevaLoPrometido_YSeGuardaEnFirebase()
    {
        var r = await Emitir();

        _cartas.Received(1).Generar(Arg.Is<DatosDeLaCarta>(d => d.NombreDelPostulante == "Ana Pérez" && d.Identificacion == "V-12345678"
            && d.Programa == "Beca Excelencia" && d.Universidad == _universidad.Nombre.Valor && d.Carrera == "Derecho"
            && d.Cobertura == "Cobertura parcial (50 %)" && d.MontoPorPeriodo == 600m && d.DuracionEnPeriodos == 4
            && d.ExigeCompromiso && d.Condiciones.Count == 1 && d.FechaLimiteDeRespuesta.Day == 8));
        await _almacen.Received(1).GuardarAsync(Arg.Any<byte[]>(), $"cartas/{_programa.Id}/{r.Valor.OfertaId}.pdf", "application/pdf", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA343_CA344_NoSeleccionada_DeOtroPrograma_ConDiscrepancia()
    {
        (await Emitir(Guid.NewGuid())).Error.Should().Be(OfertaErrors.PostulacionNoSeleccionada);

        var ajena = _seleccionada with { PostulacionId = Guid.NewGuid(), ProgramaId = Guid.NewGuid() };
        _seleccionadas.ObtenerAsync(ajena.PostulacionId, Arg.Any<CancellationToken>()).Returns(ajena);
        (await Emitir(ajena.PostulacionId)).Error.Should().Be(OfertaErrors.PostulacionNoSeleccionada);

        var discrepancia = _seleccionada with { PostulacionId = Guid.NewGuid(), TieneDiscrepancia = true };
        _seleccionadas.ObtenerAsync(discrepancia.PostulacionId, Arg.Any<CancellationToken>()).Returns(discrepancia);
        (await Emitir(discrepancia.PostulacionId)).Error.Should().Be(OfertaErrors.PostulacionConDiscrepancia);
    }

    [Fact]
    public async Task OfertaRepetida_SeRechaza()
    {
        _ofertas.ExisteVigenteParaPostulacionAsync(_seleccionada.PostulacionId, Arg.Any<CancellationToken>()).Returns(true);

        (await Emitir()).Error.Should().Be(OfertaErrors.YaExisteParaLaPostulacion);
    }

    [Fact]
    public async Task ProgramaInexistente_AjenoNoVigente_OSinPlazos()
    {
        _programas.ObtenerParaReservarAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns((ProgramaDeBeca?)null);
        (await Emitir()).Error.Should().Be(ProgramaErrors.NoEncontrado);

        Preparar(Cobertura.Total(), 5_000m);
        _coordinador.UsuarioId.Returns(Guid.NewGuid());
        (await Emitir()).Error.Should().Be(ProgramaErrors.AccesoDenegado);

        Preparar(Cobertura.Total(), 5_000m);
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(_programa, EstadoPrograma.PendienteDeAprobacion);
        (await Emitir()).Error.Should().Be(ProgramaErrors.NoVigente);

        Preparar(Cobertura.Total(), 5_000m);
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(_programa, null);
        (await Emitir()).Error.Should().Be(OfertaErrors.ProgramaSinConfiguracion);

        Preparar(Cobertura.Total(), 5_000m);
        _universidades.ObtenerPorIdAsync(_universidad.Id, Arg.Any<CancellationToken>()).Returns((UniversidadAliada?)null);
        _universidades.ObtenerParaCostoAsync(_universidad.Id, Arg.Any<CancellationToken>()).Returns((UniversidadAliada?)null);
        (await Emitir()).Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    [Fact]
    public async Task MontoFijo_NoNecesitaCosto_NiNombreDeCarreraConocido()
    {
        Preparar(Cobertura.MontoFijo(Dinero.Crear(300m).Valor).Valor, 5_000m);
        var otra = _seleccionada with { PeriodoAcademicoId = Guid.NewGuid(), CarreraId = Guid.NewGuid() };
        _seleccionadas.ObtenerAsync(_seleccionada.PostulacionId, Arg.Any<CancellationToken>()).Returns(otra);

        var r = await Emitir();

        (r.Valor.Emitida, r.Valor.MontoPorPeriodo).Should().Be((true, 300m));
        _cartas.Received(1).Generar(Arg.Is<DatosDeLaCarta>(d => d.Carrera == "—" && d.Cobertura == "Monto fijo por periodo"));
        await _ofertas.Received(1).AgregarAsync(Arg.Is<OfertaDeBeca>(o => o.CostoDeReferenciaAplicado == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfiguracionSinPlazos_NoEmite()
    {
        Preparar(Cobertura.Total(), 5_000m);
        var sinPlazos = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion([], [], null, null, null), exigeCompromiso: false).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(_programa, sinPlazos);

        (await Emitir()).Error.Should().Be(OfertaErrors.ProgramaSinConfiguracion);
    }

    [Fact]
    public async Task Emitir_DireccionSinAsignacion_PermiteLaEmision()
    {
        _coordinador.Rol.Returns(TiposDeUsuario.Direccion);
        _coordinador.UsuarioId.Returns(Guid.NewGuid());

        (await Emitir()).Valor.Emitida.Should().BeTrue();
    }

    [Fact]
    public async Task CA345_DobleBeneficio_NoEmite_YPublicaElRechazo()
    {
        Preparar(Cobertura.Total(), 5_000m);
        var causante = Guid.NewGuid();
        _becas.DelPostulanteAsync(_seleccionada.PostulanteId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns([new BecaVigente(causante, Guid.NewGuid(), true)]);

        var r = await Emitir();

        r.Valor.Emitida.Should().BeFalse();
        r.Valor.Motivo.Should().Be("NoDobleBeneficio");
        _programa.Reservas.Should().BeEmpty();
        await _ofertas.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await _seleccionadas.Received(1).RetirarDeLaBandejaAsync(_seleccionada.PostulacionId, Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<PostulacionRechazadaPorDobleBeneficio>(o,
            n => n.DomainEvent.Regla == "B" && n.DomainEvent.ProgramaDeLaBecaVigente == causante)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FA3_SinCostoDelPeriodo_NoEmite_YAlertaALaDireccion()
    {
        Preparar(Cobertura.Total(), 5_000m);
        var sinCosto = _seleccionada with { PeriodoAcademicoId = Guid.NewGuid() };
        _seleccionadas.ObtenerAsync(_seleccionada.PostulacionId, Arg.Any<CancellationToken>()).Returns(sinCosto);

        var r = await Emitir();

        (r.Valor.Emitida, r.Valor.Motivo).Should().Be((false, "CostoDeMatriculaFaltante"));
        _programa.Reservas.Should().BeEmpty();
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CostoDeMatriculaFaltante>(o,
            n => n.DomainEvent.PeriodoAcademicoId == sinCosto.PeriodoAcademicoId)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA346_PresupuestoAgotado_NoEmite_InformaElDisponible()
    {
        Preparar(Cobertura.Total(), 1_000m);

        var r = await Emitir();

        (r.Valor.Emitida, r.Valor.Motivo, r.Valor.Disponible).Should().Be((false, "PresupuestoInsuficiente", 1_000m));
        await _ofertas.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await _seleccionadas.DidNotReceiveWithAnyArgs().RetirarDeLaBandejaAsync(default, default);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<ReservaDePresupuestoRechazada>(o, _ => true)), Arg.Any<CancellationToken>());
        _cartas.DidNotReceiveWithAnyArgs().Generar(default!);
    }

    [Fact]
    public async Task CA347_CartaQueNoSeGuarda_EsErrorYNoAgregaOferta()
    {
        _almacen.GuardarAsync(default!, default!, default!, default).ThrowsAsyncForAnyArgs(new IOException("Firebase no responde"));

        var r = await Emitir();

        r.Error.Should().Be(OfertaErrors.CartaNoGuardada);
        await _ofertas.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default!, default);
    }

    [Fact]
    public async Task CartaQueNoSeGenera_EsError()
    {
        _cartas.Generar(default!).ThrowsForAnyArgs(new InvalidOperationException("fuente"));

        (await Emitir()).Error.Should().Be(OfertaErrors.CartaNoGuardada);
    }

    [Fact]
    public void Autorizacion_CoordinadorODireccion_Con2FA_SinAlcancePrevio()
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(typeof(EmitirOfertaCommand), typeof(RequiereTipoDeUsuarioAttribute))!;

        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.AdministradorFinanciero).Should().BeFalse();
        requisito.Requiere2FA.Should().BeTrue();
        typeof(IOperacionDelPrograma).IsAssignableFrom(typeof(EmitirOfertaCommand)).Should().BeFalse();
        typeof(IOperacionDelPrograma).IsAssignableFrom(typeof(PostulacionesSeleccionadasQuery)).Should().BeTrue();
    }

    [Fact]
    public async Task Bandeja_DelPrograma()
    {
        _seleccionadas.PendientesDelProgramaAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns([_seleccionada]);

        var r = await new PostulacionesSeleccionadasHandler(_seleccionadas).Handle(new PostulacionesSeleccionadasQuery(_programa.Id), CancellationToken.None);

        r.Valor.Single().NombreDelPostulante.Should().Be("Ana Pérez");
    }
}
