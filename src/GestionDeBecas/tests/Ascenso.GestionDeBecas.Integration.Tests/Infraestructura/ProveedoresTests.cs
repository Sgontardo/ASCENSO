using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Universidades;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using System.Text;

public class ProveedoresTests
{
    [Theory]
    [InlineData("Development", "http://mock:8080/", true)]
    [InlineData("Development", "https://mock/", true)]
    [InlineData("Production", "https://mock/", true)]
    [InlineData("Production", "http://mock/", false)]
    [InlineData("Staging", "http://mock/", false)]
    [InlineData(null, "http://mock/", false)]
    [InlineData("Development", "ftp://mock/", false)]
    [InlineData("Development", "http://user@mock/", false)]
    public void Esquema_segun_entorno(string? entorno, string url, bool permitido)
    {
        var id = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = entorno,
            ["GESTION_BECAS_UNIVERSIDADES:A:ID"] = id.ToString(),
            ["GESTION_BECAS_UNIVERSIDADES:A:URL"] = url,
            ["GESTION_BECAS_UNIVERSIDADES:A:TOKEN"] = "clave"
        }).Build();
        var clientes = Substitute.For<IHttpClientFactory>();
        using var http = new HttpClient();
        clientes.CreateClient("Academico").Returns(http);
        Assert.Equal(permitido, new FabricaDeProveedoresAcademicos(clientes, config).Obtener(id) != null);
    }

    [Theory]
    [InlineData(32768)]
    [InlineData(32769)]
    public async Task Revision_valida_bytes_utf8(int caracteres)
    {
        var cuerpo = new string('ñ', caracteres);
        using var http = new HttpClient(new MockHttp(new StringContent(cuerpo))) { BaseAddress = new Uri("https://localhost/") };
        var r = await new ProveedorUniversidadA(http, "clave").ObtenerReporte(Guid.NewGuid(), "doc", "2026-2", default);
        Assert.Equal(EstadoConsulta.Invalida, r.Estado);
        Assert.InRange(Encoding.UTF8.GetByteCount(r.ParaRevision!), 1, 65536);
        if (caracteres == 32768) Assert.Equal(cuerpo, r.ParaRevision);
    }

    [Fact]
    public async Task Limita_flujo_sin_longitud_declarada()
    {
        using var contenido = JsonContent.Create(new string('x', 70000));
        Assert.Null(contenido.Headers.ContentLength);
        using var http = new HttpClient(new MockHttp(contenido)) { BaseAddress = new Uri("https://localhost/") };
        var r = await new ProveedorUniversidadB(http, "clave").ObtenerReporte(Guid.NewGuid(), "doc", "2026-2", default);
        Assert.Equal(EstadoConsulta.Invalida, r.Estado);
        Assert.Contains("64 KiB", r.ParaRevision);
    }
    sealed class MockHttp(object respuesta) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("clave", request.Headers.Authorization?.Parameter);
            return Task.FromResult(new HttpResponseMessage { Content = respuesta as HttpContent ?? JsonContent.Create(respuesta) });
        }
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Normaliza_y_rechaza_identidad_erronea(bool a)
    {
        var id = Guid.NewGuid();
        object json = a ? new { universidadId = id, periodo = "2026-2", identificacion = "doc", promedio = 8.4, aprobadas = 3, reprobadas = 0, estadoMatricula = "Inscrito", version = 1, referencia = "ref" }
            : new { universidadId = id, periodo = "2026-2", student = new { document = "doc" }, academic = new { average = 16.8 }, subjects = new { passed = 3, failed = 0 }, enrollment = new { status = "active" }, version = 1, referencia = "ref" };
        using var http = new HttpClient(new MockHttp(json)) { BaseAddress = new Uri("https://localhost/") };
        IProveedorEstatusAcademico api = a ? new ProveedorUniversidadA(http, "clave") : new ProveedorUniversidadB(http, "clave");
        Assert.Equal(16.8m, (await api.ObtenerReporte(id, "doc", "2026-2", default)).Reporte!.Nota);
        Assert.Equal(EstadoConsulta.Invalida, (await api.ObtenerReporte(id, "otro", "2026-2", default)).Estado);
    }
}
