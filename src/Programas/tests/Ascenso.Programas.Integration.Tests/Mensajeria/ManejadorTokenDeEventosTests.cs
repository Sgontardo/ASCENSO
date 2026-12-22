using System.Net;
using System.Net.Http.Json;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Mensajeria;

/// <summary>
/// RF-37 / HU-70 / HU-71: Programas adjunta el JWT M2M de <c>PROGRAMAS_EVENTOS_*</c> al publicar en
/// <c>POST /internos/eventos</c>, cachea el token, lo invalida ante 401 y deja pasar sin cabecera en desarrollo
/// local cuando faltan credenciales.
/// </summary>
public sealed class ManejadorTokenDeEventosTests
{
    [Fact]
    public async Task ManejadorTokenDeEventos_ConCredencialesEventos_AdjuntaBearerYCacheaToken()
    {
        using var keycloak = new KeycloakFalso();
        using var destino = new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var configuracion = Configuracion();
        using var manejador = new ManejadorTokenDeEventos(new FabricaDeClientes(keycloak), configuracion)
        {
            InnerHandler = destino
        };
        using var http = new HttpClient(manejador);

        await http.GetAsync("http://destino.prueba/internos/eventos");
        await http.GetAsync("http://destino.prueba/internos/eventos");

        destino.Autorizaciones.Should().Equal("Bearer token-1", "Bearer token-1");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=programas-eventos")
            .And.Contain("client_secret=secreto-eventos");
    }

    [Fact]
    public async Task ManejadorTokenDeEventos_Ante401_InvalidaTokenYRenuevaEnSiguiente()
    {
        using var keycloak = new KeycloakFalso();
        var intentos = 0;
        using var destino = new DestinoFalso(_ =>
            Interlocked.Increment(ref intentos) == 1
                ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : new HttpResponseMessage(HttpStatusCode.OK));
        var configuracion = Configuracion();
        using var manejador = new ManejadorTokenDeEventos(new FabricaDeClientes(keycloak), configuracion)
        {
            InnerHandler = destino
        };
        using var http = new HttpClient(manejador);

        var primero = await http.GetAsync("http://destino.prueba/internos/eventos");
        var segundo = await http.GetAsync("http://destino.prueba/internos/eventos");

        primero.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        segundo.StatusCode.Should().Be(HttpStatusCode.OK);
        destino.Autorizaciones.Should().Equal("Bearer token-1", "Bearer token-2");
        keycloak.Formularios.Should().HaveCount(2);
    }

    [Fact]
    public async Task ManejadorTokenDeEventos_SinCredencialesEventos_DejaPasarSinCabecera()
    {
        using var keycloak = new KeycloakFalso();
        using var destino = new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var configuracion = Configuracion(conCredenciales: false);
        using var manejador = new ManejadorTokenDeEventos(new FabricaDeClientes(keycloak), configuracion)
        {
            InnerHandler = destino
        };
        using var http = new HttpClient(manejador);

        await http.GetAsync("http://destino.prueba/internos/eventos");
        await http.GetAsync("http://destino.prueba/internos/eventos");

        destino.Autorizaciones.Should().OnlyContain(a => a == null);
        keycloak.Formularios.Should().BeEmpty();
    }

    [Fact]
    public async Task PublicadorDeIntegracionHttp_ConCredencialesEventos_EnviaBearer()
    {
        using var keycloak = new KeycloakFalso();
        using var destino = new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Programas"] = "Host=localhost;Database=programas;Username=x;Password=x",
            ["PROGRAMAS_CLAVE_CIFRADO"] = Convert.ToBase64String(new byte[32]),
            ["KEYCLOAK_URL"] = "http://keycloak.prueba",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["PROGRAMAS_EVENTOS_CLIENT_ID"] = "programas-eventos",
            ["PROGRAMAS_EVENTOS_CLIENT_SECRET"] = "secreto-eventos",
            ["EVENTOS_DESTINOS"] = "http://destino.prueba/internos/eventos",
            ["Hangfire:Habilitado"] = "false"
        }).Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddInfrastructure(configuracion);
        servicios.AddHttpClient(ManejadorTokenDeEventos.NombreClienteToken)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        servicios.AddHttpClient(nameof(PublicadorDeIntegracionHttp))
            .ConfigurePrimaryHttpMessageHandler(() => destino);
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();

        await publicador.Publicar(Mensaje());

        destino.Autorizaciones.Should().ContainSingle().Which.Should().Be("Bearer token-1");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("client_id=programas-eventos")
            .And.Contain("client_secret=secreto-eventos");
    }

    private static IConfiguration Configuracion(bool conCredenciales = true)
    {
        var valores = new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "http://keycloak.prueba",
            ["KEYCLOAK_REALM"] = "ascenso"
        };
        if (conCredenciales)
        {
            valores["PROGRAMAS_EVENTOS_CLIENT_ID"] = "programas-eventos";
            valores["PROGRAMAS_EVENTOS_CLIENT_SECRET"] = "secreto-eventos";
        }
        return new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
    }

    private static MensajeDeOutbox Mensaje() => new()
    {
        Id = Guid.NewGuid(),
        Tipo = "EventoDePrueba",
        Contenido = """{"valor":1}""",
        OcurridoEn = DateTimeOffset.UtcNow,
        Correlacion = "corr-m2m"
    };

    private sealed class FabricaDeClientes(HttpMessageHandler keycloak) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(keycloak, disposeHandler: false);
    }

    private sealed class KeycloakFalso : HttpMessageHandler
    {
        private int _numero;
        public List<string> Formularios { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var formulario = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            Formularios.Add(formulario);
            var numero = Interlocked.Increment(ref _numero);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = $"token-{numero}", expires_in = 300 })
            };
        }
    }

    private sealed class DestinoFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<string?> Autorizaciones { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Autorizaciones.Add(request.Headers.Authorization?.ToString());
            return Task.FromResult(responder(request));
        }
    }
}
