using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Calendario;
using Ascenso.Administracion.Domain.Calendario;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Calendario;

public class ManejadoresDelCalendarioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 7, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly CalendarioAcademico _calendario = CalendarioAcademico.Nuevo();
    private readonly IConsultaDeUsoDePeriodo _uso = Substitute.For<IConsultaDeUsoDePeriodo>();
    private readonly IFechaDeLaFundacion _fecha = Substitute.For<IFechaDeLaFundacion>();
    private readonly ManejadoresDelCalendario _manejadores;

    public ManejadoresDelCalendarioTests()
    {
        var repositorio = Substitute.For<ICalendarioAcademicoRepository>();
        repositorio.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(_calendario);
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        _fecha.Hoy.Returns(new DateOnly(2026, 3, 1));
        _manejadores = new ManejadoresDelCalendario(repositorio, _uso, _fecha, reloj);
    }

    private Task Crear(string codigo, string inicio, string fin) =>
        _manejadores.Handle(new CrearPeriodoAcademico(codigo, DateOnly.Parse(inicio), DateOnly.Parse(fin)), default);

    [Fact]
    public async Task Crear_ConCodigoInvalido_DevuelveErrorDeValidacion()
    {
        var resultado = await _manejadores.Handle(
            new CrearPeriodoAcademico("2026-I", new DateOnly(2026, 8, 1), new DateOnly(2026, 12, 1)), default);

        resultado.Error.Codigo.Should().StartWith("Validacion.");
    }

    [Fact]
    public async Task Crear_DevuelveElPeriodoConSuId()
    {
        var resultado = await _manejadores.Handle(
            new CrearPeriodoAcademico("2026-1", new DateOnly(2026, 2, 1), new DateOnly(2026, 7, 31)), default);

        resultado.Valor.Codigo.Should().Be("2026-1");
        resultado.Valor.Id.Should().NotBeEmpty();
        resultado.Valor.Estado.Should().Be(EstadoDePeriodo.Actual);
    }

    [Fact]
    public async Task Eliminar_SiNoSePuedeVerificarElUso_NoElimina()
    {
        await Crear("2026-1", "2026-02-01", "2026-07-31");
        await Crear("2026-2", "2026-08-15", "2026-12-15");
        _uso.EstaLigadoAsync(Arg.Any<CodigoDePeriodo>(), Arg.Any<CancellationToken>()).Returns((bool?)null);

        var resultado = await _manejadores.Handle(new EliminarPeriodoAcademico("2026-2"), default);

        resultado.Error.Should().Be(ErroresDeIntegracion.UsoDePeriodoNoVerificable);
        _calendario.Buscar(CodigoDePeriodo.Crear("2026-2").Valor).Should().NotBeNull();
    }

    [Fact]
    public async Task Eliminar_FuturoSinUso_Elimina()
    {
        await Crear("2026-1", "2026-02-01", "2026-07-31");
        await Crear("2026-2", "2026-08-15", "2026-12-15");
        _uso.EstaLigadoAsync(Arg.Any<CodigoDePeriodo>(), Arg.Any<CancellationToken>()).Returns(false);

        (await _manejadores.Handle(new EliminarPeriodoAcademico("2026-2"), default)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task Eliminar_ElActual_NoPreguntaPorElUso()
    {
        await Crear("2026-1", "2026-02-01", "2026-07-31");

        var resultado = await _manejadores.Handle(new EliminarPeriodoAcademico("2026-1"), default);

        resultado.Error.Codigo.Should().Be("Calendario.SoloFuturoEliminable");
        await _uso.DidNotReceive().EstaLigadoAsync(Arg.Any<CodigoDePeriodo>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarPeriodoSegunFecha_UsaLaFechaDeLaFundacion()
    {
        await Crear("2026-1", "2026-02-01", "2026-07-31");
        await Crear("2026-2", "2026-08-15", "2026-12-15");
        _fecha.Hoy.Returns(new DateOnly(2026, 8, 15));

        var resultado = await _manejadores.Handle(new CambiarPeriodoSegunFecha(), default);

        resultado.Valor.Should().BeTrue();
        _calendario.Actual!.Codigo.Valor.Should().Be("2026-2");
    }

    [Fact]
    public void ActivacionAnticipada_SinConfirmacion_NoPasaLaValidacion()
    {
        var validador = new ValidadorDeConfirmacion();

        validador.Validate(new ActivarPeriodoAnticipadamente("2026-2", "motivo", Confirmado: false))
            .IsValid.Should().BeFalse();
    }
}
