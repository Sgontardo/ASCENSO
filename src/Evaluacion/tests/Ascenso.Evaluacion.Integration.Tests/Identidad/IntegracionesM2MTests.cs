using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Identidad;

/// <summary>
/// RF-37 / HU-70 / HU-71 / HU-77: Evaluación adjunta JWT M2M al consultar conflictos del Coordinador en
/// Administración (<c>EVALUACION_ADMINISTRACION_*</c>) y al publicar sus eventos (<c>EVALUACION_EVENTOS_*</c>).
/// </summary>
public sealed class IntegracionesM2MTests
{
    [Fact]
    public async Task ConflictosDelCoordinador_ConCredencialesAdministracion_EnviaBearer()
    {
        using var keycloak = new KeycloakFalso();
        using var administracion = new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { tieneConflicto = true })
        });
        using var servicios = CrearServicios(keycloak, administracion, new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        using var alcance = servicios.CreateScope();
        var conflictos = alcance.ServiceProvider.GetRequiredService<IConflictosDelCoordinador>();
        var postulante = PostulanteId.Nuevo();

        var resultado = await conflictos.Obtener(UsuarioId.Nuevo(), postulante);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.TieneConflictoCon(postulante).Should().BeTrue();
        administracion.Peticiones.Should().ContainSingle();
        administracion.Peticiones[0].Autorizacion.Should().Be("Bearer token-1");
        administracion.Peticiones[0].Ruta.Should().Be("/api/conflictos-de-interes");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=evaluacion-administracion")
            .And.Contain("client_secret=secreto-administracion");
    }

    [Fact]
    public async Task ConflictosDelCoordinador_Ante401_InvalidaTokenYRenuevaEnSiguiente()
    {
        using var keycloak = new KeycloakFalso();
        var intentos = 0;
        using var administracion = new DestinoFalso(_ =>
            Interlocked.Increment(ref intentos) == 1
                ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { tieneConflicto = false }) });
        using var servicios = CrearServicios(keycloak, administracion, new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        using var alcance = servicios.CreateScope();
        var conflictos = alcance.ServiceProvider.GetRequiredService<IConflictosDelCoordinador>();

        var primero = await conflictos.Obtener(UsuarioId.Nuevo(), PostulanteId.Nuevo());
        var segundo = await conflictos.Obtener(UsuarioId.Nuevo(), PostulanteId.Nuevo());

        primero.EsFallo.Should().BeTrue();
        segundo.EsExito.Should().BeTrue();
        administracion.Peticiones.Select(p => p.Autorizacion).Should().Equal("Bearer token-1", "Bearer token-2");
        keycloak.Formularios.Should().HaveCount(2);
    }

    [Fact]
    public async Task PublicadorDeIntegracionHttp_ConCredencialesEventos_EnviaBearer()
    {
        using var keycloak = new KeycloakFalso();
        using var destino = new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var servicios = CrearServicios(keycloak, new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)), destino);
        using var alcance = servicios.CreateScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();

        await publicador.Publicar(Mensaje());

        destino.Peticiones.Should().ContainSingle();
        destino.Peticiones[0].Autorizacion.Should().Be("Bearer token-1");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("client_id=evaluacion-eventos")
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
        using var servicios = CrearServicios(keycloak, new DestinoFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)), destino);
        using var alcance = servicios.CreateScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();
        var mensaje = Mensaje();

        var publicar = () => publicador.Publicar(mensaje);
        await publicar.Should().ThrowAsync<HttpRequestException>();
        await publicador.Publicar(mensaje);

        destino.Peticiones.Select(p => p.Autorizacion).Should().Equal("Bearer token-1", "Bearer token-2");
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

    private static ServiceProvider CrearServicios(
        KeycloakFalso keycloak, DestinoFalso administracion, DestinoFalso destino)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Evaluacion"] = "Host=localhost;Database=evaluacion;Username=x;Password=x",
            ["Keycloak:UsarDirectorioSimulado"] = "true",
            ["CatalogoDeCiclos:UsarSimulado"] = "true",
            ["CatalogoDePostulaciones:UsarSimulado"] = "true",
            ["ConsultaDeExpediente:UsarSimulada"] = "true",
            ["CondicionesDelPrograma:UsarSimulado"] = "true",
            ["Hangfire:Habilitado"] = "false",
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.prueba/realms/ascenso",
            ["AREA7_CONFLICTOS_URL"] = "http://administracion.prueba/api",
            ["EVALUACION_ADMINISTRACION_CLIENT_ID"] = "evaluacion-administracion",
            ["EVALUACION_ADMINISTRACION_CLIENT_SECRET"] = "secreto-administracion",
            ["EVALUACION_EVENTOS_CLIENT_ID"] = "evaluacion-eventos",
            ["EVALUACION_EVENTOS_CLIENT_SECRET"] = "secreto-eventos",
            ["EVENTOS_DESTINOS"] = "http://destino.prueba/internos/eventos"
        }).Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AgregarInfraestructura(configuracion);
        servicios.AddHttpClient(AutenticacionDeServicio.ClienteIdentidad)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        servicios.AddHttpClient(nameof(IConflictosDelCoordinador))
            .ConfigurePrimaryHttpMessageHandler(() => administracion);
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
