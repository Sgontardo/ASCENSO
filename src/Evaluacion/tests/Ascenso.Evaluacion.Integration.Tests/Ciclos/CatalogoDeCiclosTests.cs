using System.Net;
using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Ciclos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Ciclos;

/// <summary>
/// Capa anticorrupción hacia el ciclo de postulación del Área 1 (HU-03): el adaptador HTTP traduce la respuesta
/// y el 404, y el simulado lee los ciclos de la configuración (D-A2-08).
/// </summary>
public class CatalogoDeCiclosTests
{
    private static readonly Guid Ciclo = Guid.NewGuid();
    private static readonly Guid Programa = Guid.NewGuid();
    private static readonly Guid Periodo = Guid.NewGuid();

    /// <summary>Servidor del Área 1 simulado: conoce un solo ciclo y guarda las solicitudes recibidas.</summary>
    private sealed class Area1Simulada : HttpMessageHandler
    {
        public List<HttpRequestMessage> Solicitudes { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            Solicitudes.Add(solicitud);
            return Task.FromResult(solicitud.RequestUri!.AbsolutePath == $"/api/postulaciones/ciclos/{Ciclo}"
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        $$"""{"id":"{{Ciclo}}","programaId":"{{Programa}}","apertura":"2026-11-10T04:00:00-04:00","nombre":"2026-2027","periodoAcademicoId":"{{Periodo}}"}""",
                        Encoding.UTF8, "application/json")
                }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private static (CatalogoDeCiclosHttp Catalogo, Area1Simulada Servidor) Http()
    {
        var servidor = new Area1Simulada();
        var http = new HttpClient(servidor) { BaseAddress = new Uri("http://area1.local/api/postulaciones/") };
        return (new CatalogoDeCiclosHttp(http), servidor);
    }

    [Fact]
    public async Task Http_TraduceElCiclo_ConLaAperturaEnUtc()
    {
        var (catalogo, servidor) = Http();

        var ciclo = await catalogo.Obtener(new CicloId(Ciclo));

        ciclo.Should().Be(new CicloDePostulacion(
            new CicloId(Ciclo), new ProgramaId(Programa),
            new DateTimeOffset(2026, 11, 10, 8, 0, 0, TimeSpan.Zero), Periodo));
        ciclo!.PeriodoAcademicoId.Should().Be(Periodo);
        ciclo.Apertura.Offset.Should().Be(TimeSpan.Zero);
        servidor.Solicitudes.Should().ContainSingle().Which.Method.Should().Be(HttpMethod.Get);
    }

    [Fact]
    public async Task Http_SinPeriodoAcademico_DevuelveElPeriodoNulo()
    {
        var servidor = new HttpMessageHandlerSinPeriodo();
        var catalogo = new CatalogoDeCiclosHttp(
            new HttpClient(servidor) { BaseAddress = new Uri("http://area1.local/api/postulaciones/") });

        var ciclo = await catalogo.Obtener(new CicloId(Ciclo));

        ciclo!.PeriodoAcademicoId.Should().BeNull();
    }

    private sealed class HttpMessageHandlerSinPeriodo : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"id":"{{Ciclo}}","programaId":"{{Programa}}","apertura":"2026-11-10T04:00:00-04:00"}""",
                    Encoding.UTF8, "application/json")
            });
    }

    [Fact]
    public async Task Http_UnCicloQueNoExiste_DevuelveNull()
    {
        var (catalogo, _) = Http();

        (await catalogo.Obtener(CicloId.Nuevo())).Should().BeNull();
    }

    [Fact]
    public async Task Simulado_LeeLosCiclosDeLaConfiguracion()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CatalogoDeCiclosSimulado:Ciclos:0:Id"] = Ciclo.ToString(),
            ["CatalogoDeCiclosSimulado:Ciclos:0:ProgramaId"] = Programa.ToString(),
            ["CatalogoDeCiclosSimulado:Ciclos:0:Apertura"] = "2026-11-10T08:00:00Z",
            ["CatalogoDeCiclosSimulado:Ciclos:0:PeriodoAcademicoId"] = Periodo.ToString()
        }).Build();
        var catalogo = CatalogoDeCiclosSimulado.Desde(configuracion);

        var ciclo = await catalogo.Obtener(new CicloId(Ciclo));

        ciclo!.ProgramaId.Should().Be(new ProgramaId(Programa));
        ciclo.PeriodoAcademicoId.Should().Be(Periodo);
        ciclo.Apertura.Should().Be(new DateTimeOffset(2026, 11, 10, 8, 0, 0, TimeSpan.Zero));
        (await catalogo.Obtener(CicloId.Nuevo())).Should().BeNull();
    }

    private static IConfiguration Configuracion(params (string Clave, string Valor)[] valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Evaluacion"] = "Host=localhost;Database=evaluacion",
                ["Keycloak:UsarDirectorioSimulado"] = "true",
                ["CatalogoDePostulaciones:UsarSimulado"] = "true", // HU-16: aquí solo se prueba el catálogo de ciclos
                ["ConsultaDeExpediente:UsarSimulada"] = "true",
                ["CondicionesDelPrograma:UsarSimulado"] = "true", ["ConflictosDelCoordinador:UsarSimulado"] = "true"
            }.Concat(valores.Select(v => new KeyValuePair<string, string?>(v.Clave, v.Valor)))).Build();

    [Fact]
    public void SinUrlNiSimulado_ElServicioNoArranca()
    {
        var registrar = () => new ServiceCollection().AgregarInfraestructura(Configuracion());

        registrar.Should().Throw<InvalidOperationException>().WithMessage($"*{DependencyInjection.ClaveCatalogoDeCiclos}*");
    }

    [Fact]
    public void ConUrl_SeRegistraElAdaptadorHttp()
    {
        using var servicios = new ServiceCollection().AddLogging()
            .AgregarInfraestructura(Configuracion((DependencyInjection.ClaveCatalogoDeCiclos, "http://area1.local/api/postulaciones")))
            .BuildServiceProvider();

        servicios.GetRequiredService<ICatalogoDeCiclos>().Should().BeOfType<CatalogoDeCiclosHttp>();
    }

    [Fact]
    public void ConElSimuladoPedido_SeRegistraElSimulado()
    {
        using var servicios = new ServiceCollection().AddLogging()
            .AgregarInfraestructura(Configuracion((CatalogoDeCiclosSimulado.ClaveUsar, "true")))
            .BuildServiceProvider();

        servicios.GetRequiredService<ICatalogoDeCiclos>().Should().BeOfType<CatalogoDeCiclosSimulado>();
    }
}
