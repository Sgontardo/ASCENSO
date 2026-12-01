using System.Text.Json;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Domain.Universidades.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Universidades;

/// <summary>HU-31 tareas 3.1 y 3.3: registrar, corregir y consultar costos de matrícula (CA-31.1, CA-31.4, FA-1, FA-2).</summary>
public class CostosHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo2027 = Guid.NewGuid();

    private readonly IUniversidadAliadaRepository _universidades = Substitute.For<IUniversidadAliadaRepository>();
    private readonly IPeriodoAcademicoReader _periodos = Substitute.For<IPeriodoAcademicoReader>();
    private readonly IUsoDeCostosDeMatricula _usos = Substitute.For<IUsoDeCostosDeMatricula>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IUsuarioActual _direccion = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly UniversidadAliada _u = UniversidadAliadaTestsFabrica.Registrada();

    public CostosHandlersTests()
    {
        _direccion.UsuarioId.Returns(Guid.NewGuid());
        _direccion.Rol.Returns(TiposDeUsuario.Direccion);
        _reloj.Ahora.Returns(Ahora);
        _periodos.ExisteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        _universidades.ObtenerPorIdAsync(_u.Id, Arg.Any<CancellationToken>()).Returns(_u);
        _universidades.ObtenerParaCostoAsync(_u.Id, Arg.Any<CancellationToken>()).Returns(_u);
    }

    private Guid Carrera(string nombre) => _u.CarrerasActivas.Single(c => c.Nombre.Valor == nombre).Id;
    private Guid Periodo2026 => _u.Costos.Single(c => c.CarreraId == Carrera("Derecho")).PeriodoAcademicoId;

    private RegistrarCostosDeMatriculaHandler Registrar() => new(_universidades, _periodos, _direccion, _reloj, _publisher);
    private CorregirCostoDeMatriculaHandler Corregir() => new(_universidades, _usos, _direccion, _reloj, _publisher);

    [Fact]
    public async Task CA311_Registrar_PublicaCostoDeMatriculaRegistrado()
    {
        var r = await Registrar().Handle(new RegistrarCostosDeMatriculaCommand(_u.Id, Periodo2027,
            [new CostoDeCarreraDto(Carrera("Derecho"), 1_350m)]), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        _u.ObtenerCosto(Carrera("Derecho"), Periodo2027)!.Monto.Valor.Should().Be(1_350m);
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CostoDeMatriculaRegistrado>(o, n => n.DomainEvent.PeriodoAcademicoId == Periodo2027)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_PeriodoInexistente_UniversidadInexistente_MontoConDecimales()
    {
        _periodos.ExisteAsync(Periodo2027, Arg.Any<CancellationToken>()).Returns(false);

        (await Registrar().Handle(new RegistrarCostosDeMatriculaCommand(_u.Id, Periodo2027, [new CostoDeCarreraDto(Carrera("Derecho"), 1m)]), CancellationToken.None))
            .Error.Should().Be(ProgramaErrors.PeriodoInexistente);
        (await Registrar().Handle(new RegistrarCostosDeMatriculaCommand(Guid.NewGuid(), Guid.NewGuid(), [new CostoDeCarreraDto(Guid.NewGuid(), 1m)]), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
        (await Registrar().Handle(new RegistrarCostosDeMatriculaCommand(_u.Id, Guid.NewGuid(), [new CostoDeCarreraDto(Carrera("Derecho"), 1.001m)]), CancellationToken.None))
            .Error.Codigo.Should().Be(CostoErrors.CodigoMontoInvalido);
        (await Registrar().Handle(new RegistrarCostosDeMatriculaCommand(_u.Id, Guid.NewGuid(), null!), CancellationToken.None))
            .Error.Should().Be(CostoErrors.SinCostos);
    }

    [Fact]
    public async Task FA1_Corregir_CostoNoUsado_ConsultaElUsoYPublica()
    {
        var derecho = Carrera("Derecho");
        _usos.SeUsoAsync(_u.Id, derecho, Periodo2026, Arg.Any<CancellationToken>()).Returns(false);

        var r = await Corregir().Handle(new CorregirCostoDeMatriculaCommand(_u.Id, derecho, Periodo2026, 1_250m, "Error de transcripción"), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        await _usos.Received(1).SeUsoAsync(_u.Id, derecho, Periodo2026, Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(Arg.Is<object>(o => NotificacionDe.Es<CostoDeMatriculaCorregido>(o, n => n.DomainEvent.MontoNuevo == 1_250m)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA314_Corregir_CostoUsado_SeRechaza()
    {
        _usos.SeUsoAsync(default, default, default, default).ReturnsForAnyArgs(true);

        (await Corregir().Handle(new CorregirCostoDeMatriculaCommand(_u.Id, Carrera("Derecho"), Periodo2026, 1_250m, "Error de transcripción"), CancellationToken.None))
            .Error.Should().Be(CostoErrors.YaUsadoEnCalculos);
    }

    [Fact]
    public async Task Corregir_SinJustificacion_MontoInvalido_UniversidadInexistente()
    {
        (await Corregir().Handle(new CorregirCostoDeMatriculaCommand(_u.Id, Carrera("Derecho"), Periodo2026, 1_250m, "x"), CancellationToken.None))
            .Error.Should().Be(CostoErrors.JustificacionInvalida);
        (await Corregir().Handle(new CorregirCostoDeMatriculaCommand(_u.Id, Carrera("Derecho"), Periodo2026, 1.001m, "Error de transcripción"), CancellationToken.None))
            .Error.Codigo.Should().Be(CostoErrors.CodigoMontoInvalido);
        (await Corregir().Handle(new CorregirCostoDeMatriculaCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, "Error de transcripción"), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    [Fact]
    public async Task Historial_PorCarreraConSusPeriodosYCorrecciones()
    {
        var derecho = Carrera("Derecho");
        _u.RegistrarCostos(Periodo2027, [new CostoNuevo(derecho, Dinero.Crear(1_350m).Valor)], Guid.NewGuid(), Ahora);
        _u.CorregirCosto(derecho, Periodo2027, Dinero.Crear(1_400m).Valor, Justificacion.Crear("Error de transcripción").Valor, false, Guid.NewGuid(), Ahora);

        var r = await new HistorialDeCostosHandler(_universidades).Handle(new HistorialDeCostosQuery(_u.Id), CancellationToken.None);

        var carrera = r.Valor.Single(c => c.CarreraId == derecho);
        carrera.Activa.Should().BeTrue();
        carrera.Costos.Should().HaveCount(2);
        carrera.Costos.Single(c => c.PeriodoAcademicoId == Periodo2027).Correcciones.Single().MontoAnterior.Should().Be(1_350m);
        (await new HistorialDeCostosHandler(_universidades).Handle(new HistorialDeCostosQuery(Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(UniversidadErrors.NoEncontrada);
    }

    [Theory]
    [InlineData(typeof(RegistrarCostosDeMatriculaCommand))]
    [InlineData(typeof(CorregirCostoDeMatriculaCommand))]
    public void RN12_SoloLaDireccionRegistraYCorrige(Type comando)
    {
        var requisito = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(comando, typeof(RequiereTipoDeUsuarioAttribute))!;

        requisito.Permite(TiposDeUsuario.Direccion).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeFalse();
        requisito.Requiere2FA.Should().BeTrue();
    }

    [Fact]
    public void ValidadorDeCorreccion_ExigeJustificacion()
    {
        new CorregirCostoDeMatriculaValidator().Validate(new CorregirCostoDeMatriculaCommand(Guid.Empty, Guid.Empty, Guid.Empty, 0, ""))
            .Errors.Select(e => e.PropertyName).Should().Contain("Justificacion");
        new RegistrarCostosDeMatriculaValidator().Validate(new RegistrarCostosDeMatriculaCommand(Guid.Empty, Guid.Empty, []))
            .Errors.Select(e => e.PropertyName).Should().Contain(["PeriodoAcademicoId", "Costos"]);
    }

    // ── Bitácora ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bitacora_CostoRegistradoYCorregidoConJustificacion()
    {
        var bitacora = Substitute.For<IBitacora>();
        var carrera = Guid.NewGuid();
        await new CostoDeMatriculaRegistradoBitacoraHandler(bitacora).Handle(new DomainEventNotification<CostoDeMatriculaRegistrado>(
            new CostoDeMatriculaRegistrado(_u.Id, Periodo2027, [new CostoRegistrado(carrera, 1_350m)], Ahora), Guid.NewGuid(), "Direccion", "Registro"), CancellationToken.None);
        await new CostoDeMatriculaCorregidoBitacoraHandler(bitacora).Handle(new DomainEventNotification<CostoDeMatriculaCorregido>(
            new CostoDeMatriculaCorregido(_u.Id, carrera, Periodo2027, 1_350m, 1_400m, "Error de transcripción", Ahora), Guid.NewGuid(), "Direccion", "otra"), CancellationToken.None);

        var entradas = bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().ToList();
        entradas.Select(e => e.Evento).Should().Equal(nameof(CostoDeMatriculaRegistrado), nameof(CostoDeMatriculaCorregido));
        JsonSerializer.Serialize(entradas[1].Datos).Should().Contain("1350").And.Contain("1400");
        entradas[1].Justificacion.Should().Be("Error de transcripción");
    }
}
