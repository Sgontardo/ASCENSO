using System.Net;
using System.Net.Http.Json;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Autorizacion;
using Ascenso.Reporteria.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Reporteria.Integration.Tests.Seguridad;

/// <summary>
/// HU-71 / contrato §5.2: AutorizacionHttp adjunta JWT M2M (REPORTERIA_ADMINISTRACION_*), invalida ante 401 y
/// falla cerrado fuera de Development cuando faltan credenciales.
/// </summary>
public sealed class AutorizacionHttpM2MTests
{
    [Fact]
    public async Task Obtener_Responde200_EnviaBearerConClientCredentials()
    {
        using var escenario = new Escenario();
        var usuario = Guid.NewGuid();
        var autorizacion = escenario.Crear((solicitud, _) =>
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/autorizacion/contexto/{usuario}");
            return Task.FromResult(Json(HttpStatusCode.OK, new { activo = true, permisos = new[] { "ConsultarBitacora" }, alcance = "Todos", programas = Array.Empty<Guid>() }));
        });

        var resultado = await autorizacion.ObtenerAsync(new UsuarioId(usuario), "Direccion");

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Activo.Should().BeTrue();
        resultado.Valor.Todos.Should().BeTrue();
        escenario.LlamadasDeToken.Should().Be(1);
        escenario.Autorizaciones.Should().ContainSingle().Which.Should().Be("Bearer token-1");
        escenario.FormulariosDeToken.Should().ContainSingle()
            .Which.Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=reporteria-administracion")
            .And.Contain("client_secret=secreto-reporteria");
    }

    [Fact]
    public async Task Obtener_PrimerIntento401_InvalidaTokenYRenoVoca()
    {
        using var escenario = new Escenario();
        var usuario = Guid.NewGuid();
        var intentos = 0;
        var autorizacion = escenario.Crear((_, _) => Interlocked.Increment(ref intentos) == 1
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized))
            : Task.FromResult(Json(HttpStatusCode.OK, new { activo = true, permisos = Array.Empty<string>(), alcance = "Todos", programas = Array.Empty<Guid>() })));

        var primero = await autorizacion.ObtenerAsync(new UsuarioId(usuario), "Direccion");
        var segundo = await autorizacion.ObtenerAsync(new UsuarioId(usuario), "Direccion");

        primero.EsFallo.Should().BeTrue();
        segundo.EsExito.Should().BeTrue();
        escenario.LlamadasDeToken.Should().Be(2);
        escenario.Autorizaciones.Should().Equal("Bearer token-1", "Bearer token-2");
    }

    [Fact]
    public async Task Obtener_SinCredencialesFueraDeDevelopment_DevuelveNoDisponibleSinLlamarAdministracion()
    {
        using var escenario = new Escenario();
        var autorizacion = escenario.Crear(
            (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new { activo = true, permisos = Array.Empty<string>(), alcance = "Todos", programas = Array.Empty<Guid>() })),
            clientId: null, clientSecret: null, ambiente: "Production");

        var resultado = await autorizacion.ObtenerAsync(new UsuarioId(Guid.NewGuid()), "Direccion");

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.AutorizacionNoDisponible");
        escenario.LlamadasDeAdministracion.Should().Be(0);
        escenario.LlamadasDeToken.Should().Be(0);
    }

    [Fact]
    public async Task Obtener_Timeout_DevuelveNoDisponible()
    {
        using var escenario = new Escenario();
        var autorizacion = escenario.Crear(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Json(HttpStatusCode.OK, new { activo = true, permisos = Array.Empty<string>(), alcance = "Todos", programas = Array.Empty<Guid>() });
        }, timeout: TimeSpan.FromMilliseconds(80));

        var resultado = await autorizacion.ObtenerAsync(new UsuarioId(Guid.NewGuid()), "Direccion");

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.AutorizacionNoDisponible");
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private sealed class EntornoDePrueba(string ambiente) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = ambiente;
        public string ApplicationName { get; set; } = "Ascenso.Reporteria.Integration.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Escenario : IDisposable
    {
        private readonly List<IDisposable> _desechables = new();

        public List<string?> Autorizaciones { get; } = new();
        public List<string> FormulariosDeToken { get; } = new();
        public int LlamadasDeToken;
        public int LlamadasDeAdministracion;

        public AutorizacionHttp Crear(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder,
            string? clientId = "reporteria-administracion",
            string? clientSecret = "secreto-reporteria",
            string ambiente = "Development",
            TimeSpan? timeout = null)
        {
            var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["KEYCLOAK_URL"] = "http://keycloak.prueba",
                ["KEYCLOAK_REALM"] = "ascenso",
                ["REPORTERIA_ADMINISTRACION_CLIENT_ID"] = clientId,
                ["REPORTERIA_ADMINISTRACION_CLIENT_SECRET"] = clientSecret,
                ["AREA7_AUTORIZACION_URL"] = "http://administracion.prueba"
            }).Build();

            var manejadorDeToken = new ManejadorFalso(async (solicitud, ct) =>
            {
                var numero = Interlocked.Increment(ref LlamadasDeToken);
                FormulariosDeToken.Add(await solicitud.Content!.ReadAsStringAsync(ct));
                return Json(HttpStatusCode.OK, new { access_token = $"token-{numero}", expires_in = 300 });
            });
            var fabrica = Substitute.For<IHttpClientFactory>();
            fabrica.CreateClient(ProveedorDeTokenDeServicio.NombreCliente)
                .Returns(_ => new HttpClient(manejadorDeToken, disposeHandler: false));
            var proveedor = new ProveedorDeTokenDeServicio(fabrica, configuracion);
            _desechables.Add(proveedor);
            _desechables.Add(manejadorDeToken);

            var entorno = Substitute.For<IHostEnvironment>();
            entorno.EnvironmentName.Returns(ambiente);

            var manejadorToken = new ManejadorTokenDeServicio(proveedor, configuracion,
                "REPORTERIA_ADMINISTRACION_CLIENT_ID", "REPORTERIA_ADMINISTRACION_CLIENT_SECRET", entorno)
            {
                InnerHandler = new ManejadorFalso(async (solicitud, ct) =>
                {
                    Interlocked.Increment(ref LlamadasDeAdministracion);
                    Autorizaciones.Add(solicitud.Headers.Authorization?.ToString());
                    return await responder(solicitud, ct);
                })
            };
            var http = new HttpClient(manejadorToken, disposeHandler: true)
            {
                BaseAddress = new Uri("http://administracion.prueba/"),
                Timeout = timeout ?? TimeSpan.FromSeconds(5)
            };
            _desechables.Add(http);

            return new AutorizacionHttp(http, NullLogger<AutorizacionHttp>.Instance);
        }

        public void Dispose()
        {
            foreach (var desechable in _desechables) desechable.Dispose();
        }
    }

    private sealed class ManejadorFalso(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
