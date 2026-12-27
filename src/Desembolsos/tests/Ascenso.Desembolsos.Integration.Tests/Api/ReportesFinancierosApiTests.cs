using Xunit;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using NSubstitute;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Net;
using Hangfire;
using Hangfire.PostgreSql;
namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public class ReportesFinancierosApiTests(PostgresFixture pg)
{
    const string Ruta = "/api/desembolsos/reportes/financiero";
    [Fact]
    public async Task ReportesFinancierosApi_ConsultaSinArchivo_ConservaFiltros()
    {
        using var api = new ApiDePrueba(pg);
        using var host = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddSingleton<IPresupuestoProgramaPort, PresupuestoProgramaSimulado>()));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(UsuarioId.Nuevo(), ["Direccion"], null));
        var p = Guid.NewGuid();
        var b = Guid.NewGuid();
        var cal = Guid.NewGuid();
        await using var db = pg.CrearContexto();
        db.BecasParaPagos.Add(new() { BecaId = b, ProgramaId = p, Periodo = "2026-I", PeriodoAnio = 2026, PeriodoNumero = 1, Moneda = "USD", Estado = "Suspendida" });
        db.Calendarios.Add(new() { BecaId = b, CalendarioId = cal, Periodo = "2026-I", PeriodoAnio = 2026, PeriodoNumero = 1, Moneda = "USD" });
        db.Desembolsos.Add(new() { CalendarioId = cal, DesembolsoId = Guid.NewGuid(), Estado = "Pagado", PagoMonto = 12000 });
        db.Desembolsos.Add(new() { CalendarioId = cal, DesembolsoId = Guid.NewGuid(), Estado = "Devuelto", PagoMonto = 300, DevolucionMonto = 300 });
        db.Desembolsos.Add(new() { CalendarioId = cal, DesembolsoId = Guid.NewGuid(), Estado = "Detenido", Monto = 600 });
        await db.SaveChangesAsync();
        var c = new Criterios([p], ["2026-1"], null, false, null);
        var res = await client.PostAsJsonAsync(Ruta, c);
        var r = (await res.Content.ReadFromJsonAsync<RespuestaReporte>())!;
        var fila = Assert.Single(r.Filas!);
        Assert.Equal(18000m, fila.Disponible);
        Assert.Equal(600m, fila.Presupuesto.LiberadoPorRevocacion);
        Assert.Equal(300m, fila.Local.MontoPorResolver);
        Assert.False(db.Bitacora.Any(x => x.CorrelacionId == r.Id.ToString()));
        var filtro = c with { Donante = Guid.NewGuid() };
        var vacio = await client.PostAsJsonAsync(Ruta, filtro);
        var sinDatos = (await vacio.Content.ReadFromJsonAsync<RespuestaReporte>())!;
        Assert.Equal("Sin datos", sinDatos.Estado);
        Assert.Equal(filtro.Donante, sinDatos.Criterios.Donante);
    }
    [Theory]
    [InlineData("Becario", true)]
    [InlineData("MiembroComite", true)]
    [InlineData("Direccion", false)]
    [InlineData("AdministradorFinanciero", false)]
    public async Task ReportesFinancierosApi_SinPermisoValido_DeniegaAcceso(string rol, bool otp)
    {
        using var api = new ApiDePrueba(pg);
        using var client = api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), [rol], null, segundoFactor: otp));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Ruta, new { })).StatusCode);
    }

    [Theory]
    [InlineData("PDF", false)]
    [InlineData("CSV", true)]
    public async Task ReportesFinancierosApi_AlExportarReporte_ExportaYRevalida(string formato, bool grande)
    {
        using var api = new ApiDePrueba(pg);
        var cola = Substitute.For<IEncoladorDeReportes>();
        cola.Disponible.Returns(true);
        var alcance = Substitute.For<IAlcanceDeProgramas>();
        var id = Guid.NewGuid();
        var u = UsuarioId.Nuevo();
        alcance.Obtener(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new[] { id });
        using var host = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton(cola);
            s.AddSingleton(alcance);
            s.AddSingleton<IPresupuestoProgramaPort, PresupuestoProgramaSimulado>();
            s.AddSingleton<IAlmacenDeArchivos, AlmacenSimulado>();
        }));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(u, ["Coordinador"], null));
        var c = new Criterios(grande ? null : [id], ["2026-1"], null, true, formato);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Ruta, c with { Programas = [Guid.NewGuid()] })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Ruta, c with { Formato = null })).StatusCode);
        var res = await client.PostAsJsonAsync(Ruta, c);
        Assert.Equal(grande ? HttpStatusCode.Accepted : HttpStatusCode.OK, res.StatusCode);
        var r = (await res.Content.ReadFromJsonAsync<RespuestaReporte>())!;
        if (grande)
        {
            cola.Received().Encolar(r.Id);
            await using var scope = host.Services.CreateAsyncScope();
            var job = scope.ServiceProvider.GetRequiredService<GenerarReporteFinancieroJob>();
            await job.Ejecutar(r.Id, default);
            await job.Ejecutar(r.Id, default);
        }
        var url = $"{Ruta}/{r.Id}";
        var final = await client.GetFromJsonAsync<RespuestaReporte>(url);
        Assert.Equal(30000m, Assert.Single(final!.Filas!).Disponible);
        Assert.NotNull(final.FechaDeCorte);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url + "/archivo")).StatusCode);
        await using var db = pg.CrearContexto();
        var bit = Assert.Single(db.Bitacora.Where(x => x.ActorId == u.Valor && x.Evento == "ReporteFinancieroExportado"));
        Assert.Contains(formato, bit.DatosJson);
        if (grande) Assert.DoesNotContain("https", Assert.Single(db.Outbox.Where(x => x.Id == r.Id)).PayloadJson);
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(UsuarioId.Nuevo(), ["Direccion"], null));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(u, ["Coordinador"], null));
        alcance.Obtener(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new[] { Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url + "/archivo")).StatusCode);
    }

    [Fact]
    public async Task ReportesFinancierosApi_ConTrabajoEnSegundoPlano_NoBloqueaConfirmacion()
    {
        using var api = new ApiDePrueba(pg);
        var inicio = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var seguir = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var programa = Guid.NewGuid();
        var port = Substitute.For<IPresupuestoProgramaPort>();
        port.Listar(Arg.Any<CancellationToken>()).Returns(new[] { programa });
        port.ObtenerResumen(programa, "2026-1", Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            inicio.TrySetResult();
            await seguir.Task.WaitAsync(TimeSpan.FromSeconds(60));
            return new Presupuesto(programa, "Programa", "2026-1", "USD", 50000, 10000, 9600, 400, 600,
                [new(programa, "Donante", 50000)]);
        });
        using var host = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton(port);
            s.AddSingleton<IAlmacenDeArchivos, AlmacenSimulado>();
            s.AddHangfire(h => h.UsePostgreSqlStorage(o => o.UseNpgsqlConnection(pg.CadenaDeConexion),
                new PostgreSqlStorageOptions { SchemaName = "hangfire_hu50", QueuePollInterval = TimeSpan.FromSeconds(1) }));
            s.AddHangfireServer(o => o.WorkerCount = 1);
        }));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(UsuarioId.Nuevo(), ["AdministradorFinanciero"], null));
        var res = await client.PostAsJsonAsync(Ruta, new Criterios(null, ["2026-1"], null, true, "CSV"));
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        var r = (await res.Content.ReadFromJsonAsync<RespuestaReporte>())!;
        await inicio.Task.WaitAsync(TimeSpan.FromSeconds(30));
        try
        {
            using var pagos = new ConfirmacionDeDesembolsoApiTests(pg);
            await pagos.CA_43_1_flujo_completo_lista_programado_solicita_codigo_confirma_y_publica_DesembolsoPagado()
                .WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally { seguir.TrySetResult(); }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using var db = pg.CrearContexto();
        while (!db.Outbox.Any(x => x.Id == r.Id && x.TipoEvento == "ReporteFinancieroListo"))
            await Task.Delay(100, timeout.Token);
    }
}
