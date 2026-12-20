using System.Net;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Calendario;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

public class ConsultaDePeriodoAdapterTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ConsultaDePeriodoAdapter Crear(ManejadorHttpFalso manejador) =>
        new(new HttpClient(manejador) { BaseAddress = new Uri("http://calendario.prueba/") });

    private static object Cuerpo(string codigo = "2026-1", string inicio = "2026-03-01", string fin = "2026-06-30") =>
        new { codigo, fechaInicio = inicio, fechaFin = fin };

    [Fact]
    public async Task Coincide_devuelve_false_si_el_periodo_no_existe()
    {
        var id = Guid.NewGuid();
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Vacia(HttpStatusCode.NotFound));
        var coincide = await Crear(manejador).CoincideAsync(id, PeriodoAcademico.Crear("2026-1").Valor,
            new DateOnly(2026, 3, 1), Ct);

        coincide.Should().BeFalse();
        manejador.Rutas.Should().Equal($"/api/calendario/periodos/{id}");
    }

    [Theory]
    [InlineData("Actual", 2, 28, true)]
    [InlineData("Activo", 2, 28, false)]
    [InlineData("Futuro", 2, 28, false)]
    [InlineData("Planificado", 2, 28, false)]
    [InlineData(null, 3, 1, true)]
    [InlineData("Anterior", 6, 30, true)]
    [InlineData("Actual", 7, 1, false)]
    public async Task Coincide_admite_activacion_anticipada_y_respeta_el_fin(
        string? estado, int mes, int dia, bool esperado)
    {
        var id = Guid.NewGuid();
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Json(HttpStatusCode.OK,
            new { id, codigo = "2026-I", fechaInicio = "2026-03-01", fechaFin = "2026-06-30", estado }));
        var coincide = await Crear(manejador).CoincideAsync(id, PeriodoAcademico.Crear("2026-1").Valor,
            new DateOnly(2026, mes, dia), Ct);

        coincide.Should().Be(esperado);
    }

    [Fact]
    public async Task Obtener_por_codigo_traduce_el_periodo_con_sus_fechas()
    {
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Json(HttpStatusCode.OK, Cuerpo()));

        var r = await Crear(manejador).ObtenerAsync(PeriodoAcademico.Crear("2026-1").Valor, Ct);

        r.Should().NotBeNull();
        r!.Codigo.Codigo.Should().Be("2026-1");
        r.FechaInicio.Should().Be(new DateOnly(2026, 3, 1));
        r.FechaFin.Should().Be(new DateOnly(2026, 6, 30));
        manejador.Rutas.Should().Equal("/api/calendario/periodos/por-codigo/2026-1");
    }

    [Fact]
    public async Task Obtener_actual_usa_periodo_actual()
    {
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Json(HttpStatusCode.OK, Cuerpo("2026-I")));

        var r = await Crear(manejador).ObtenerActualAsync(Ct);

        r!.Codigo.Should().Be(PeriodoAcademico.Crear("2026-1").Valor); // formatos equivalentes
        manejador.Rutas.Should().Equal("/api/calendario/periodo-actual");
    }

    [Fact]
    public async Task Respuesta_404_es_null_en_ambas_consultas()
    {
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Vacia(HttpStatusCode.NotFound));
        var adaptador = Crear(manejador);

        (await adaptador.ObtenerAsync(PeriodoAcademico.Crear("2030-1").Valor, Ct)).Should().BeNull();
        (await adaptador.ObtenerActualAsync(Ct)).Should().BeNull();
    }

    [Fact]
    public async Task Error_5xx_lanza_HttpRequestException()
    {
        var manejador = new ManejadorHttpFalso(_ => ManejadorHttpFalso.Vacia(HttpStatusCode.BadGateway));

        var accion = () => Crear(manejador).ObtenerActualAsync(Ct);

        await accion.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Respuesta_sin_fechas_lanza()
    {
        var manejador = new ManejadorHttpFalso(_ =>
            ManejadorHttpFalso.Json(HttpStatusCode.OK, new { codigo = "2026-1" })); // el contrato viejo del Área 1

        var accion = () => Crear(manejador).ObtenerActualAsync(Ct);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Fin_anterior_al_inicio_lanza()
    {
        var manejador = new ManejadorHttpFalso(_ =>
            ManejadorHttpFalso.Json(HttpStatusCode.OK, Cuerpo(inicio: "2026-06-30", fin: "2026-03-01")));

        var accion = () => Crear(manejador).ObtenerActualAsync(Ct);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }
}

public class SimuladosDelCalendarioTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task Periodo_simulado_1_es_marzo_a_junio_y_el_2_es_septiembre_a_diciembre()
    {
        var simulada = new ConsultaDePeriodoSimulada();

        var uno = await simulada.ObtenerAsync(PeriodoAcademico.Crear("2026-1").Valor, Ct);
        var dos = await simulada.ObtenerAsync(PeriodoAcademico.Crear("2026-II").Valor, Ct);

        uno!.FechaInicio.Should().Be(new DateOnly(2026, 3, 1));
        uno.FechaFin.Should().Be(new DateOnly(2026, 6, 30));
        dos!.FechaInicio.Should().Be(new DateOnly(2026, 9, 1));
        dos.FechaFin.Should().Be(new DateOnly(2026, 12, 31));
        (await simulada.ObtenerAsync(PeriodoAcademico.Crear("2026-3").Valor, Ct)).Should().BeNull();
        (await simulada.ObtenerActualAsync(Ct))!.Codigo.Codigo.Should().Be("2026-1");
    }

    [Fact]
    public async Task La_beca_simulada_no_existe_en_ninguna_fuente()
    {
        (await new BecaOtorgadaPortSimulado().ObtenerAsync(BecaId.Nuevo(), Ct)).Should().BeNull();
    }
}
