using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Aperturas;
using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Application.Tests.Aperturas;

/// <summary>
/// Emisión idempotente de PeriodoDeReporteAbierto y VentanaDeRenovacionAbierta (§2.2).
/// </summary>
public class EmisionDeAperturasAcademicasTests
{
    private static readonly DateTimeOffset Ahora = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly PeriodoActualParaAperturas Periodo =
        new(Guid.NewGuid(), "2026-2", new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 26));

    private readonly ICalendarioParaAperturas _calendario = Substitute.For<ICalendarioParaAperturas>();
    private readonly RepositorioFalso _repositorio = new();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public EmisionDeAperturasAcademicasTests()
    {
        _reloj.Ahora.Returns(Ahora);
        _calendario.ObtenerPeriodoActualAsync(Arg.Any<CancellationToken>()).Returns(Periodo);
    }

    private sealed class RepositorioFalso : IRepositorioDeAperturasAcademicas
    {
        public List<ProgramaDeBeca> Programas { get; } = [];
        public List<MensajeDeApertura> Mensajes { get; } = [];
        public bool LlamadoAProgramas { get; private set; }

        public Task<IReadOnlyList<ProgramaDeBeca>> ObtenerProgramasVigentesAsync(CancellationToken ct = default)
        {
            LlamadoAProgramas = true;
            return Task.FromResult<IReadOnlyList<ProgramaDeBeca>>(Programas);
        }

        public Task<bool> ExisteEventoAsync(Guid eventoId, CancellationToken ct = default)
            => Task.FromResult(Mensajes.Any(m => m.EventoId == eventoId));

        public Task AgregarEventoAsync(MensajeDeApertura mensaje, CancellationToken ct = default)
        {
            Mensajes.Add(mensaje);
            return Task.CompletedTask;
        }
    }

    private static ProgramaDeBeca ProgramaVigente(int? diasReporte = 20, int? ventana = 30)
    {
        var configuracion = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [], [], ReglasDeRenovacion.Crear(14m, ventana, false).Valor,
            PlazosDelPrograma.Crear(10, 5, 60, diasReporte, 3).Valor, null), true).Valor;
        var programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Aperturas " + Guid.NewGuid().ToString("N")[..6]).Valor,
            null, Guid.NewGuid(), Cobertura.Total(), Cupo.Crear(5).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false,
            Guid.NewGuid(), [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(10_000m).Valor)], Ahora).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(programa, EstadoPrograma.Vigente);
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Configuracion))!.SetValue(programa, configuracion);
        return programa;
    }

    private static Guid Determinista(string texto)
        => new(SHA256.HashData(Encoding.UTF8.GetBytes(texto)).AsSpan(0, 16));

    [Fact]
    public async Task EmitePeriodoYVentana_ConEventoIdDeterministaYFechasEsperadas()
    {
        var programa = ProgramaVigente();
        _repositorio.Programas.Add(programa);
        var emision = new EmisionDeAperturasAcademicas(_calendario, _repositorio, _reloj);

        var emitidos = await emision.EmitirAsync();

        emitidos.Should().Be(2);
        _repositorio.Mensajes.Should().HaveCount(2);

        var reporte = _repositorio.Mensajes.Single(m => m.Tipo == "PeriodoDeReporteAbierto");
        reporte.EventoId.Should().Be(Determinista($"PeriodoDeReporteAbierto:{programa.Id:D}:{Periodo.Id:D}"));
        reporte.Correlacion.Should().Be("apertura-2026-2");
        reporte.OcurridoEn.Should().Be(Ahora);
        using (var json = JsonDocument.Parse(reporte.ContenidoJson))
        {
            var raiz = json.RootElement;
            raiz.GetProperty("periodoAcademicoId").GetGuid().Should().Be(Periodo.Id);
            raiz.GetProperty("periodo").GetString().Should().Be("2026-2");
            raiz.GetProperty("fechaLimiteDeEntrega").GetString().Should().Be("2027-02-15");
            raiz.GetProperty("programaId").GetGuid().Should().Be(programa.Id);
        }

        var ventana = _repositorio.Mensajes.Single(m => m.Tipo == "VentanaDeRenovacionAbierta");
        ventana.EventoId.Should().Be(Determinista($"VentanaDeRenovacionAbierta:{programa.Id:D}:{Periodo.Id:D}:v1"));
        ventana.Correlacion.Should().Be("ventana-2026-2");
        using (var json = JsonDocument.Parse(ventana.ContenidoJson))
        {
            var raiz = json.RootElement;
            raiz.GetProperty("programaId").GetGuid().Should().Be(programa.Id);
            raiz.GetProperty("periodoAcademicoId").GetGuid().Should().Be(Periodo.Id);
            raiz.GetProperty("periodo").GetString().Should().Be("2026-2");
            var desde = raiz.GetProperty("desde").GetDateTimeOffset();
            var hasta = raiz.GetProperty("hasta").GetDateTimeOffset();
            hasta.Should().Be(new DateTimeOffset(2027, 1, 26, 23, 59, 59, TimeSpan.FromHours(-4)));
            desde.Should().Be(hasta.AddDays(-30));
            desde.Should().BeBefore(hasta);
            raiz.GetProperty("version").GetInt32().Should().Be(1);
        }
    }

    [Fact]
    public async Task Reejecucion_EsIdempotentePorEventoId()
    {
        var programa = ProgramaVigente();
        _repositorio.Programas.Add(programa);
        var emision = new EmisionDeAperturasAcademicas(_calendario, _repositorio, _reloj);

        (await emision.EmitirAsync()).Should().Be(2);
        (await emision.EmitirAsync()).Should().Be(0);

        _repositorio.Mensajes.Should().HaveCount(2);
        _repositorio.Mensajes.Select(m => m.EventoId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task CalendarioCaidoONull_NoEmiteAperturasParciales()
    {
        var programa = ProgramaVigente();
        _repositorio.Programas.Add(programa);
        _calendario.ObtenerPeriodoActualAsync(Arg.Any<CancellationToken>())
            .Returns<Task<PeriodoActualParaAperturas?>>(_ => throw new HttpRequestException("caído"));
        var advertencias = new List<string>();
        var emision = new EmisionDeAperturasAcademicas(_calendario, _repositorio, _reloj, advertencias.Add);

        (await emision.EmitirAsync()).Should().Be(0);
        _repositorio.Mensajes.Should().BeEmpty();
        _repositorio.LlamadoAProgramas.Should().BeFalse();
        advertencias.Should().ContainSingle();

        _calendario.ObtenerPeriodoActualAsync(Arg.Any<CancellationToken>())
            .Returns((PeriodoActualParaAperturas?)null);
        (await emision.EmitirAsync()).Should().Be(0);
        _repositorio.Mensajes.Should().BeEmpty();
    }

    [Fact]
    public async Task SoloEmiteElTipoConfigurado_YOmiteProgramasNoVigentes()
    {
        var programa = ProgramaVigente(diasReporte: 20, ventana: 0);
        var noVigente = ProgramaVigente();
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(noVigente, EstadoPrograma.EnConfiguracion);
        _repositorio.Programas.Add(programa);
        _repositorio.Programas.Add(noVigente);
        var emision = new EmisionDeAperturasAcademicas(_calendario, _repositorio, _reloj);

        (await emision.EmitirAsync()).Should().Be(1);
        _repositorio.Mensajes.Should().ContainSingle().Which.Tipo.Should().Be("PeriodoDeReporteAbierto");
    }
}
