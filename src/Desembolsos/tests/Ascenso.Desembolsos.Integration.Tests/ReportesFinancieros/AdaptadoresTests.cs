using Xunit;
using Ascenso.Desembolsos.Application.ReportesFinancieros;

using Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using System.Net.Http.Json;
public class AdaptadoresTests
{
    [Fact]
    public async Task AdaptadorDeReportes_EnModoSimulado_SoloAsignaAlUsuarioIndicado()
    {
        var id = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var simulado = new AlcanceSimulado($"{id}={programa}");
        Assert.Equal(programa, Assert.Single(await simulado.Obtener(id, default)));
        Assert.Empty(await simulado.Obtener(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task AdaptadorDeReportes_AlLeerPresupuesto_AceptaSoloImportesDelPeriodoConfirmado()
    {
        var id = Guid.NewGuid();
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["AREA3_PROGRAMAS_URL"] = "http://prueba" }).Build();
        using var http = new HttpClient(new Servidor(new
        {
            cifras = new
            {
                programaId = id,
                nombre = "A",
                presupuestoTotal = 100,
                periodo = "2026-1",
                moneda = "USD",
                ofertasEmitidas = 10,
                becasSinDesembolsar = 20,
                renovacionesPendientes = 5
            },
            aportesPorDonante = new[] { new Aporte(id, "Fundación", 100) }
        }));
        var port = new PresupuestoProgramaAdapter(http, cfg);
        var p = await port.ObtenerResumen(id, "2026-1", default);
        Assert.Equal(35, p.Comprometido);
        Assert.Null(p.LiberadoPorRevocacion);
        Assert.Equal("Fundación", Assert.Single(p.Aportes).Nombre);
        await Assert.ThrowsAsync<HttpRequestException>(() => port.ObtenerResumen(id, "2025-1", default));
    }
    sealed class Servidor(object datos) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage { Content = JsonContent.Create(datos) });
    }
    [Fact]
    public async Task AdaptadorDeReportes_AlConsultarPrograma_ObtieneContextoYResumen()
    {
        var id = Guid.NewGuid();
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["AREA7_AUTORIZACION_URL"] = "http://prueba", ["AREA3_PROGRAMAS_URL"] = "http://prueba" }).Build();
        var cliente = new HttpClient(new Servidor(new { usuarioId = id, activo = true, programas = new[] { id } }));
        Assert.Contains(id, await new AlcanceDeProgramasHttp(cliente, cfg).Obtener(id, default));
        var clienteTodos = new HttpClient(new Servidor(new { usuarioId = id, activo = true, alcance = "Todos", programas = Array.Empty<Guid>() }));
        Assert.True((await new AlcanceDeProgramasHttp(clienteTodos, cfg).ObtenerAlcance(id, default)).Todos);
        var http = new HttpClient(new Servidor(new
        {
            cifras = new
            {
                programaId = id,
                nombre = "A",
                presupuestoTotal = 1,
                ofertasEmitidas = 0,
                becasSinDesembolsar = 0,
                renovacionesPendientes = 0
            },
            aportesPorDonante = Array.Empty<Aporte>()
        }));
        await Assert.ThrowsAsync<HttpRequestException>(() => new PresupuestoProgramaAdapter(http, cfg).ObtenerResumen(id, "2026-1", default));
    }

    [Fact]
    public async Task AdaptadorDeReportes_AnteErrorHttpEnAlmacen_LanzaHttpRequestException()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["FIREBASE_STORAGE_BUCKET"] = "bucket-prueba" }).Build();
        using var firebase = new AlmacenDeArchivosFirebase(cfg);
        await Assert.ThrowsAsync<HttpRequestException>(() => firebase.Guardar("reportes-financieros/x.csv", [1], default));
        var archivoInvalido = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(archivoInvalido, "{no-es-json");
            var cfgInvalida = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["FIREBASE_STORAGE_BUCKET"] = "bucket-prueba", ["FIREBASE_CREDENTIALS_PATH"] = archivoInvalido }).Build();
            using var firebaseInvalido = new AlmacenDeArchivosFirebase(cfgInvalida);
            await Assert.ThrowsAsync<HttpRequestException>(() => firebaseInvalido.Enlace("reportes-financieros/x.csv", TimeSpan.FromMinutes(5), default));
        }
        finally { File.Delete(archivoInvalido); }
        var simulado = new AlmacenSimulado();
        await Assert.ThrowsAsync<HttpRequestException>(() => simulado.Enlace("reportes-financieros/inexistente.csv", TimeSpan.FromMinutes(5), default));
    }
}
