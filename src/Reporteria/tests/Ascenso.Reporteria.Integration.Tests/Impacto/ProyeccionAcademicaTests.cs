using System.Text.Json;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Impacto;
using Ascenso.Reporteria.Infrastructure.Indicadores;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Impacto;

/// <summary>
/// Tareas 1.1 y 1.2 · contrato §2.5 y §2.6: proyección de promedios del Área 5 con escala máxima, trazabilidad,
/// orden cronológico y eventos de riesgo académico.
/// </summary>
public sealed class ProyeccionAcademicaTests : IClassFixture<ApiDePrueba>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Base = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ApiDePrueba _api;

    public ProyeccionAcademicaTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Proyectar_EscalasDistintas_NormalizaYConservaValorOriginalYEscala()
    {
        var beca = Guid.NewGuid();

        (await Promedio("ReporteAcademicoRecibido", new
        {
            becaId = beca, periodo = "2026-2", promedio = 85m, escalaMaxima = 100m, origen = "Becario", reporteId = Guid.NewGuid()
        }, Base)).EsExito.Should().BeTrue();
        var fila = (await LeerPromedio(beca, "2026-2"))!;
        fila.Promedio.Should().Be(17.0000m);
        fila.PromedioOriginal.Should().Be(85m);
        fila.EscalaMaxima.Should().Be(100m);
        fila.RegistradoEn.Should().Be(Base);

        (await Promedio("ReporteAcademicoTardio", new
        {
            becaId = beca, periodo = "2026-2", promedio = 4.5m, escalaMaxima = 5m, entregaTardia = true
        }, Base.AddHours(1))).EsExito.Should().BeTrue();
        var actualizada = (await LeerPromedio(beca, "2026-2"))!;
        actualizada.Promedio.Should().Be(18.0000m);
        actualizada.PromedioOriginal.Should().Be(4.5m);
        actualizada.EscalaMaxima.Should().Be(5m);
        actualizada.RegistradoEn.Should().Be(Base.AddHours(1));

        var otra = Guid.NewGuid();
        (await Promedio("ReporteAcademicoRecibido", new
        {
            becaId = otra, periodo = "2026-2", promedio = 16.1234m, escalaMaxima = 20m, origen = "Becario", reporteId = Guid.NewGuid()
        }, Base)).EsExito.Should().BeTrue();
        (await LeerPromedio(otra, "2026-2"))!.Promedio.Should().Be(16.1234m);
    }

    [Fact]
    public async Task Proyectar_Promedio_RedondeaACuatroDecimales()
    {
        var beca = Guid.NewGuid();

        (await Promedio("ReporteAcademicoRecibido", new
        {
            becaId = beca, periodo = "2026-2", promedio = 1m, escalaMaxima = 640m, origen = "Becario", reporteId = Guid.NewGuid()
        }, Base)).EsExito.Should().BeTrue();

        (await LeerPromedio(beca, "2026-2"))!.Promedio.Should().Be(0.0313m);
    }

    [Fact]
    public async Task Proyectar_Certificado_SinPromedioNoEscribeYConPromedioAsumeEscala20()
    {
        var beca = Guid.NewGuid();
        var sinPromedio = await Promedio("ReporteAcademicoCertificadoPorUniversidad",
            new { becaId = beca, periodo = "2026-2", promedio = (decimal?)null }, Base);
        var sinCampo = await Promedio("ReporteAcademicoCertificadoPorUniversidad",
            new { becaId = beca, periodo = "2026-2", origen = "Universidad" }, Base);

        sinPromedio.EsExito.Should().BeTrue();
        sinCampo.EsExito.Should().BeTrue();
        (await LeerPromedio(beca, "2026-2")).Should().BeNull();

        var conNota = await Promedio("ReporteAcademicoCertificadoPorUniversidad", new
        {
            becaId = beca, periodo = "2026-2", promedio = 16.8m, origen = "Universidad", pendientes = Array.Empty<string>()
        }, Base);
        conNota.EsExito.Should().BeTrue();
        var fila = (await LeerPromedio(beca, "2026-2"))!;
        fila.Promedio.Should().Be(16.8m);
        fila.PromedioOriginal.Should().Be(16.8m);
        fila.EscalaMaxima.Should().Be(20m);
    }

    [Fact]
    public async Task Proyectar_ReetiquetadoSinEscalaNiReporteId_AsumeEscala20()
    {
        var reetiquetado = Guid.NewGuid();
        var resultado = await Promedio("ReporteAcademicoRecibido", new
        {
            becaId = reetiquetado, periodo = "2026-2", promedio = 15m, origen = "Universidad"
        }, Base);
        resultado.EsExito.Should().BeTrue();
        var fila = (await LeerPromedio(reetiquetado, "2026-2"))!;
        fila.Promedio.Should().Be(15.0000m);
        fila.EscalaMaxima.Should().Be(20m);

        var conReporte = Guid.NewGuid();
        var rechazado = await Promedio("ReporteAcademicoRecibido", new
        {
            becaId = conReporte, periodo = "2026-2", promedio = 15m, origen = "Universidad", reporteId = Guid.NewGuid()
        }, Base);
        rechazado.EsFallo.Should().BeTrue();
        rechazado.Error.Codigo.Should().Be("Validacion.EventoIncompleto");
        (await LeerPromedio(conReporte, "2026-2")).Should().BeNull();

        var conEscala = Guid.NewGuid();
        (await Promedio("ReporteAcademicoRecibido", new
        {
            becaId = conEscala, periodo = "2026-2", promedio = 16m, escalaMaxima = 20m, origen = "Universidad"
        }, Base)).EsExito.Should().BeTrue();
        (await LeerPromedio(conEscala, "2026-2"))!.EscalaMaxima.Should().Be(20m);
    }

    [Theory]
    [InlineData("ReporteAcademicoRecibido", 15, null, "Becario", null, "sin escala")]
    [InlineData("ReporteAcademicoTardio", 15, 0, "Becario", null, "escala cero")]
    [InlineData("ReporteAcademicoRecibido", 21, 20, "Becario", null, "promedio mayor a escala")]
    [InlineData("ReporteAcademicoRecibido", -1, 20, "Becario", null, "promedio negativo")]
    [InlineData("ReporteAcademicoRecibido", 15, null, "Universidad", "reporte", "universidad con reporteId sin escala")]
    [InlineData("RendimientoAcademicoRegistrado", 16, null, null, null, "evento legado sin escala")]
    [InlineData("ReporteAcademicoValidado", 16, -5, null, null, "escala negativa")]
    public async Task Proyectar_EscalaInvalidaOFueraDeRango_SeRechazaSinAsumirVeinte(
        string tipo, int promedio, int? escalaMaxima, string? origen, string? marcador, string _)
    {
        var beca = Guid.NewGuid();
        var contenido = new Dictionary<string, object?>
        {
            ["becaId"] = beca, ["periodo"] = "2026-2", ["promedio"] = (decimal)promedio
        };
        if (escalaMaxima is { } escala) contenido["escalaMaxima"] = (decimal)escala;
        if (origen is not null) contenido["origen"] = origen;
        if (marcador is not null) contenido["reporteId"] = Guid.NewGuid();

        var resultado = await Promedio(tipo, contenido, Base);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.EventoIncompleto");
        (await LeerPromedio(beca, "2026-2")).Should().BeNull();
    }

    [Fact]
    public async Task Proyectar_EventoMasAntiguo_NoSobrescribeElPromedioMasReciente()
    {
        var beca = Guid.NewGuid();
        (await Promedio("ReporteAcademicoRecibido", new
        {
            becaId = beca, periodo = "2026-2", promedio = 90m, escalaMaxima = 100m, origen = "Becario", reporteId = Guid.NewGuid()
        }, Base.AddHours(2))).EsExito.Should().BeTrue();

        var antiguo = await Promedio("ReporteAcademicoTardio", new
        {
            becaId = beca, periodo = "2026-2", promedio = 50m, escalaMaxima = 100m
        }, Base);

        antiguo.EsExito.Should().BeTrue();
        var fila = (await LeerPromedio(beca, "2026-2"))!;
        fila.Promedio.Should().Be(18.0000m);
        fila.PromedioOriginal.Should().Be(90m);
        fila.RegistradoEn.Should().Be(Base.AddHours(2));
    }

    [Fact]
    public async Task Proyectar_PromedioInvalido_NoBloqueaLaProyeccionDeRiesgo()
    {
        var beca = Guid.NewGuid();
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>();
        var impacto = new ProyeccionesDeImpacto(db);
        var riesgo = new ProyeccionesDeRiesgo(db);

        var noEntregado = JsonSerializer.SerializeToElement(new { becaId = beca }, Web);
        (await riesgo.ManejarAsync(Evento("ReporteAcademicoNoEntregado", noEntregado, Base), default)).EsExito.Should().BeTrue();
        var recibidoSinEscala = JsonSerializer.SerializeToElement(new { becaId = beca }, Web);
        var resultadoImpacto = await impacto.ManejarAsync(Evento("ReporteAcademicoRecibido", recibidoSinEscala, Base.AddHours(1)), default);
        var resultadoRiesgo = await riesgo.ManejarAsync(Evento("ReporteAcademicoRecibido", recibidoSinEscala, Base.AddHours(1)), default);

        resultadoImpacto.EsFallo.Should().BeTrue();
        resultadoImpacto.Error.Codigo.Should().Be("Validacion.EventoIncompleto");
        resultadoRiesgo.EsExito.Should().BeTrue();
        (await LeerPromedio(beca, string.Empty)).Should().BeNull();
        (await LeerRiesgo(beca))!.ReporteVencido.Should().BeFalse();
    }

    [Fact]
    public async Task ProyectarRiesgo_TardioYCertificado_SeApagaRespetandoElOrdenCronologico()
    {
        var beca = Guid.NewGuid();

        (await Riesgo("ReporteAcademicoNoEntregado", beca, Base)).EsExito.Should().BeTrue();
        (await LeerRiesgo(beca))!.ReporteVencido.Should().BeTrue();

        (await Riesgo("ReporteAcademicoTardio", beca, Base.AddHours(1))).EsExito.Should().BeTrue();
        (await LeerRiesgo(beca))!.ReporteVencido.Should().BeFalse();

        (await Riesgo("ReporteAcademicoNoEntregado", beca, Base.AddHours(2))).EsExito.Should().BeTrue();
        (await Riesgo("ReporteAcademicoCertificadoPorUniversidad", beca, Base.AddHours(3))).EsExito.Should().BeTrue();
        var fila = (await LeerRiesgo(beca))!;
        fila.ReporteVencido.Should().BeFalse();
        fila.ActualizadoEn.Should().Be(Base.AddHours(3));

        (await Riesgo("ReporteAcademicoNoEntregado", beca, Base.AddHours(4))).EsExito.Should().BeTrue();
        (await Riesgo("ReporteAcademicoTardio", beca, Base.AddHours(3))).EsExito.Should().BeTrue();
        (await LeerRiesgo(beca))!.ReporteVencido.Should().BeTrue("un evento más antiguo no cambia el riesgo");
    }

    private async Task<Result> Promedio(string tipo, object contenido, DateTimeOffset cuando)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>();
        var json = JsonSerializer.SerializeToElement(contenido, Web);
        return await new ProyeccionesDeImpacto(db).ManejarAsync(Evento(tipo, json, cuando), default);
    }

    private async Task<Result> Riesgo(string tipo, Guid beca, DateTimeOffset cuando)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>();
        var json = JsonSerializer.SerializeToElement(new { becaId = beca }, Web);
        return await new ProyeccionesDeRiesgo(db).ManejarAsync(Evento(tipo, json, cuando), default);
    }

    private static EventoRecibidoParaProcesar Evento(string tipo, JsonElement contenido, DateTimeOffset cuando) =>
        new(Guid.NewGuid(), tipo, "Ascenso.Seguimiento", cuando, cuando, contenido);

    private async Task<PromedioProyectado?> LeerPromedio(Guid beca, string periodo)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Set<PromedioProyectado>().AsNoTracking()
            .SingleOrDefaultAsync(p => p.BecaId == beca && p.Periodo == periodo);
    }

    private async Task<RiesgoDeBecaProyectado?> LeerRiesgo(Guid beca)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Set<RiesgoDeBecaProyectado>().AsNoTracking()
            .SingleOrDefaultAsync(r => r.BecaId == beca);
    }
}
