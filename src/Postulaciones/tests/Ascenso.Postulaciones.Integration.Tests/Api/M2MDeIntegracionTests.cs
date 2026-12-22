using System.Net;
using System.Net.Http.Json;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

/// <summary>
/// RF-37 / HU-70 / HU-71 / HU-77: Postulaciones adjunta JWT M2M al consultar el contacto de una cuenta en
/// Administración (<c>POSTULACIONES_ADMINISTRACION_*</c>) y al publicar sus eventos (<c>POSTULACIONES_EVENTOS_*</c>),
/// invalidando el token cacheado ante 401.
/// </summary>
public sealed class M2MDeIntegracionTests
{
    [Fact]
    public async Task NombreDeCuentaHttp_ConCredencialesAdministracion_EnviaBearer()
    {
        using var keycloak = new KeycloakFalso();
        using var administracion = new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { nombre = "Ana Pérez" })
        });
        using var servicios = CrearServicios(keycloak, administracion);
        using var alcance = servicios.CreateScope();
        var puerto = alcance.ServiceProvider.GetRequiredService<INombreDeCuentaPort>();
        var cuentaId = Guid.NewGuid();

        var resultado = await puerto.Obtener(cuentaId, default);

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.Nombre.Should().Be("Ana Pérez");
        administracion.Peticiones.Should().ContainSingle();
        administracion.Peticiones[0].Autorizacion.Should().Be("Bearer token-1");
        administracion.Peticiones[0].Ruta.Should().Be($"/internos/usuarios/{cuentaId}/contacto");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=postulaciones-administracion")
            .And.Contain("client_secret=secreto-administracion");
    }

    [Fact]
    public async Task NombreDeCuentaHttp_Ante401_InvalidaTokenYRenuevaEnSiguiente()
    {
        using var keycloak = new KeycloakFalso();
        var intentos = 0;
        using var administracion = new DestinoFalso(_ =>
            Interlocked.Increment(ref intentos) == 1
                ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { nombre = "Ana Pérez" }) });
        using var servicios = CrearServicios(keycloak, administracion);
        using var alcance = servicios.CreateScope();
        var puerto = alcance.ServiceProvider.GetRequiredService<INombreDeCuentaPort>();

        var primero = await puerto.Obtener(Guid.NewGuid(), default);
        var segundo = await puerto.Obtener(Guid.NewGuid(), default);

        primero.EsFallido.Should().BeTrue();
        segundo.EsExitoso.Should().BeTrue();
        administracion.Peticiones.Select(p => p.Autorizacion).Should().Equal("Bearer token-1", "Bearer token-2");
        keycloak.Formularios.Should().HaveCount(2);
    }

    [Fact]
    public async Task PublicadorDeIntegracionHttp_ConCredencialesEventos_EnviaBearer()
    {
        using var keycloak = new KeycloakFalso();
        using var destino = new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var servicios = CrearServicios(keycloak, destino);
        using var alcance = servicios.CreateScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();

        await publicador.Publicar(Mensaje());

        destino.Peticiones.Should().ContainSingle();
        destino.Peticiones[0].Autorizacion.Should().Be("Bearer token-1");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("client_id=postulaciones-eventos")
            .And.Contain("client_secret=secreto-eventos");
    }

    [Fact]
    public async Task PublicadorDeIntegracionHttp_Ante401_InvalidaTokenYRenuevaEnSiguiente()
    {
        using var keycloak = new KeycloakFalso();
        var intentos = 0;
        using var destino = new DestinoFalso(_ =>
            Interlocked.Increment(ref intentos) == 1
                ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : new HttpResponseMessage(HttpStatusCode.OK));
        using var servicios = CrearServicios(keycloak, destino);
        using var alcance = servicios.CreateScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();
        var mensaje = Mensaje();

        var publicar = () => publicador.Publicar(mensaje);
        await publicar.Should().ThrowAsync<HttpRequestException>();
        await publicador.Publicar(mensaje);

        destino.Peticiones.Select(p => p.Autorizacion).Should().Equal("Bearer token-1", "Bearer token-2");
        keycloak.Formularios.Should().HaveCount(2);
    }

    private static OutboxRegistro Mensaje() => new()
    {
        EventoId = Guid.NewGuid(),
        Nombre = "EventoDePrueba",
        Version = 1,
        OcurridoEn = DateTimeOffset.UtcNow,
        Actor = Guid.NewGuid().ToString(),
        DatosJson = """{"valor":1}"""
    };

    private static ServiceProvider CrearServicios(KeycloakFalso keycloak, DestinoFalso destino)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postulaciones"] = "Host=localhost;Database=postulaciones;Username=x;Password=x",
            ["AREA7_AUTORIZACION_URL"] = "http://administracion.prueba",
            ["EVENTOS_DESTINOS"] = "http://destino.prueba/internos/eventos",
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.prueba/realms/ascenso",
            ["POSTULACIONES_ADMINISTRACION_CLIENT_ID"] = "postulaciones-administracion",
            ["POSTULACIONES_ADMINISTRACION_CLIENT_SECRET"] = "secreto-administracion",
            ["POSTULACIONES_EVENTOS_CLIENT_ID"] = "postulaciones-eventos",
            ["POSTULACIONES_EVENTOS_CLIENT_SECRET"] = "secreto-eventos",
            ["Hangfire:Habilitado"] = "false"
        }).Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddInfrastructure(configuracion, usarAdaptadoresSimulados: true, permitirClaveDeCifradoEfimera: true);
        servicios.AddHttpClient(AutenticacionDeServicio.ClienteKeycloak)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        servicios.AddHttpClient(nameof(INombreDeCuentaPort))
            .ConfigurePrimaryHttpMessageHandler(() => destino);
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

    private sealed class DestinoFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(string? Autorizacion, string Ruta)> Peticiones { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Peticiones.Add((request.Headers.Authorization?.ToString(), request.RequestUri!.AbsolutePath));
            return Task.FromResult(responder(request));
        }
    }
}
