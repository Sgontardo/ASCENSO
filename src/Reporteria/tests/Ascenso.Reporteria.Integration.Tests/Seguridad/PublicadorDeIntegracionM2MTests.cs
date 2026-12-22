using System.Net;
using System.Net.Http.Json;
using Ascenso.Reporteria.Infrastructure;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Ascenso.Reporteria.Integration.Tests.Seguridad;

/// <summary>
/// HU-70 / HU-71: el publicador del outbox de Reportería adjunta el JWT M2M de
/// <c>REPORTERIA_EVENTOS_CLIENT_ID</c> hacia <c>POST /internos/eventos</c> e invalida el token cacheado ante 401.
/// </summary>
public sealed class PublicadorDeIntegracionM2MTests
{
    private const string Destino = "http://destino.prueba/internos/eventos";

    [Fact]
    public async Task PublicadorDeIntegracion_ConCredencialesEventos_EnviaBearer()
    {
        using var keycloak = new KeycloakFalso();
        using var destino = new DestinoFalso();
        using var servicios = CrearServicios(keycloak, destino);

        var publicador = servicios.GetRequiredService<IPublicadorDeIntegracion>();
        await publicador.Publicar(Mensaje());

        destino.Autorizaciones.Should().ContainSingle().Which.Should().Be("Bearer token-1");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=reporteria-eventos")
            .And.Contain("client_secret=secreto-eventos");
    }

    [Fact]
    public async Task PublicadorDeIntegracion_Ante401_InvalidaTokenYRenuevaEnSiguiente()
    {
        using var keycloak = new KeycloakFalso();
        using var destino = new DestinoFalso(HttpStatusCode.Unauthorized, HttpStatusCode.OK);
        using var servicios = CrearServicios(keycloak, destino);

        var publicador = servicios.GetRequiredService<IPublicadorDeIntegracion>();
        var mensaje = Mensaje();
        var publicar = () => publicador.Publicar(mensaje);
        await publicar.Should().ThrowAsync<HttpRequestException>();
        await publicador.Publicar(mensaje);

        destino.Autorizaciones.Should().Equal("Bearer token-1", "Bearer token-2");
        keycloak.Formularios.Should().HaveCount(2);
    }

    private static MensajeDeOutbox Mensaje() => new()
    {
        Id = Guid.NewGuid(),
        Tipo = "EventoDePrueba",
        Contenido = """{"valor":1}""",
        OcurridoEn = DateTimeOffset.UtcNow,
        Correlacion = "corr-m2m"
    };

    private static ServiceProvider CrearServicios(KeycloakFalso keycloak, DestinoFalso destino)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Reporteria"] = "Host=localhost;Database=reporteria;Username=x;Password=x",
            ["KEYCLOAK_URL"] = "http://keycloak.prueba",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["REPORTERIA_EVENTOS_CLIENT_ID"] = "reporteria-eventos",
            ["REPORTERIA_EVENTOS_CLIENT_SECRET"] = "secreto-eventos",
            ["EVENTOS_DESTINOS"] = Destino,
            ["Hangfire:Habilitado"] = "false",
            ["Autorizacion:UsarSimulado"] = "true",
            ["Calendario:UsarSimulado"] = "true",
            ["DocumentosDeAuditoria:UsarSimulado"] = "true",
            ["Donantes:UsarSimulado"] = "true",
            ["AlmacenDeArchivos:UsarSimulado"] = "true"
        }).Build();

        var entorno = Substitute.For<IHostEnvironment>();
        entorno.EnvironmentName.Returns(Environments.Development);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddSingleton(entorno);
        servicios.AgregarInfraestructura(configuracion);
        servicios.AddHttpClient("KeycloakTokenDeServicio")
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        servicios.AddHttpClient(nameof(PublicadorDeIntegracionHttp))
            .ConfigurePrimaryHttpMessageHandler(() => destino);
        return servicios.BuildServiceProvider();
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

    private sealed class DestinoFalso : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _estados;

        public DestinoFalso(params HttpStatusCode[] estados) =>
            _estados = new Queue<HttpStatusCode>(estados.Length == 0 ? new[] { HttpStatusCode.OK } : estados);

        public List<string?> Autorizaciones { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Autorizaciones.Add(request.Headers.Authorization?.ToString());
            var estado = _estados.Count > 1 ? _estados.Dequeue() : _estados.Peek();
            return Task.FromResult(new HttpResponseMessage(estado));
        }
    }
}
