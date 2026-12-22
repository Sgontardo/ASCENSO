using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Administracion.Infrastructure.Calendario;
using Ascenso.Administracion.Infrastructure.Seguridad;
using Ascenso.Administracion.Domain.Calendario;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Administracion.Integration.Tests.Calendario;

/// <summary>
/// Tarea 6.3 / CA-78.6: consulta HTTP real de uso de periodo contra las Áreas 1, 3 y 5 con JWT M2M y fail-closed.
/// </summary>
public sealed class ConsultaDeUsoDePeriodoHttpTests
{
    private static readonly CodigoDePeriodo Periodo = CodigoDePeriodo.Crear("2027-1").Valor;

    [Fact]
    public async Task EstaLigado_TresAreasRespondenFalse_DevuelveFalse()
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear((_, _) => Json(HttpStatusCode.OK, new { enUso = false }));

        var resultado = await consulta.EstaLigadoAsync(Periodo);

        resultado.Should().BeFalse();
        escenario.LlamadasDeContacto.Should().Be(3);
        escenario.LlamadasDeToken.Should().Be(1);
        escenario.Autorizaciones.Should().OnlyContain(a => a == "Bearer token-1");
        escenario.Rutas.Should().BeEquivalentTo(new[]
        {
            "http://postulacion.prueba/internos/periodos/2027-1/en-uso",
            "http://programas.prueba/internos/periodos/2027-1/en-uso",
            "http://gestion.prueba/internos/periodos/2027-1/en-uso"
        });
    }

    [Fact]
    public async Task EstaLigado_AreaRespondeEnUso_DevuelveTrue()
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear((solicitud, _) => solicitud.RequestUri!.Host == "programas.prueba"
            ? Json(HttpStatusCode.OK, new { enUso = true })
            : Json(HttpStatusCode.OK, new { enUso = false }));

        var resultado = await consulta.EstaLigadoAsync(Periodo);

        resultado.Should().BeTrue();
        escenario.LlamadasDeContacto.Should().Be(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task EstaLigado_AreaRespondeError_DevuelveNull(HttpStatusCode estado)
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear((solicitud, _) => solicitud.RequestUri!.Host == "programas.prueba"
            ? new HttpResponseMessage(estado)
            : Json(HttpStatusCode.OK, new { enUso = false }));

        var resultado = await consulta.EstaLigadoAsync(Periodo);

        resultado.Should().BeNull();
    }

    [Fact]
    public async Task EstaLigado_AreaRespondeJsonInvalido_DevuelveNull()
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{no-es-json", Encoding.UTF8, "application/json")
        });

        (await consulta.EstaLigadoAsync(Periodo)).Should().BeNull();
    }

    [Fact]
    public async Task EstaLigado_AreaRespondeSinCampoEnUso_DevuelveNull()
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear((_, _) => Json(HttpStatusCode.OK, new { estado = "libre" }));

        (await consulta.EstaLigadoAsync(Periodo)).Should().BeNull();
    }

    [Fact]
    public async Task EstaLigado_TimeoutEnArea_DevuelveNull()
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Json(HttpStatusCode.OK, new { enUso = false });
        }, timeout: TimeSpan.FromMilliseconds(80));

        (await consulta.EstaLigadoAsync(Periodo)).Should().BeNull();
    }

    [Fact]
    public async Task EstaLigado_PrimerIntento401_InvalidaTokenYRenoVoca()
    {
        using var escenario = new Escenario();
        var intentos = 0;
        var consulta = escenario.Crear((_, _) => Interlocked.Increment(ref intentos) == 1
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : Json(HttpStatusCode.OK, new { enUso = false }));

        var primero = await consulta.EstaLigadoAsync(Periodo);
        var segundo = await consulta.EstaLigadoAsync(Periodo);

        primero.Should().BeNull();
        segundo.Should().BeFalse();
        escenario.LlamadasDeToken.Should().Be(2);
        escenario.Autorizaciones.Should().Contain("Bearer token-1").And.Contain("Bearer token-2");
    }

    [Fact]
    public async Task EstaLigado_FaltaCredencialesFueraDeDevelopment_DevuelveNullSinLlamarAreas()
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear((_, _) => Json(HttpStatusCode.OK, new { enUso = false }),
            clientId: null, clientSecret: null, ambiente: "Production");

        (await consulta.EstaLigadoAsync(Periodo)).Should().BeNull();
        escenario.LlamadasDeContacto.Should().Be(0);
        escenario.LlamadasDeToken.Should().Be(0);
    }

    [Fact]
    public async Task EstaLigado_SinCredencialesEnDevelopment_DejaPasarSinCabecera()
    {
        using var escenario = new Escenario();
        var consulta = escenario.Crear((_, _) => Json(HttpStatusCode.OK, new { enUso = false }),
            clientId: null, clientSecret: null, ambiente: "Development");

        (await consulta.EstaLigadoAsync(Periodo)).Should().BeFalse();
        escenario.LlamadasDeToken.Should().Be(0);
        escenario.Autorizaciones.Should().OnlyContain(a => a == null);
    }

    [Fact]
    public async Task EstaLigado_FaltaUnaUrl_DevuelveNullSinLlamarAreas()
    {
        using var escenario = new Escenario(omitirUrl: "AREA5_GESTION_BECAS_URL");
        var consulta = escenario.Crear((_, _) => Json(HttpStatusCode.OK, new { enUso = false }));

        (await consulta.EstaLigadoAsync(Periodo)).Should().BeNull();
        escenario.LlamadasDeContacto.Should().Be(0);
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private sealed class EntornoDePrueba(string ambiente) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = ambiente;
        public string ApplicationName { get; set; } = "Ascenso.Administracion.Integration.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Escenario : IDisposable
    {
        private readonly List<IDisposable> _desechables = new();
        private readonly string? _omitirUrl;

        public List<string?> Autorizaciones { get; } = new();
        public List<string> Rutas { get; } = new();
        public List<string> FormulariosDeToken { get; } = new();
        public int LlamadasDeToken;
        public int LlamadasDeContacto;

        public Escenario(string? omitirUrl = null) => _omitirUrl = omitirUrl;

        public ConsultaDeUsoDePeriodoHttp Crear(
            Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder,
            string? clientId = "administracion-calendario",
            string? clientSecret = "secreto-calendario",
            string ambiente = "Development",
            TimeSpan? timeout = null) =>
            Crear((solicitud, _) => Task.FromResult(responder(solicitud, CancellationToken.None)),
                clientId, clientSecret, ambiente, timeout);

        public ConsultaDeUsoDePeriodoHttp Crear(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder,
            string? clientId = "administracion-calendario",
            string? clientSecret = "secreto-calendario",
            string ambiente = "Development",
            TimeSpan? timeout = null)
        {
            var valores = new Dictionary<string, string?>
            {
                ["KEYCLOAK_URL"] = "http://keycloak.prueba",
                ["KEYCLOAK_REALM"] = "ascenso",
                ["ADMINISTRACION_CALENDARIO_CLIENT_ID"] = clientId,
                ["ADMINISTRACION_CALENDARIO_CLIENT_SECRET"] = clientSecret,
                ["AREA1_POSTULACIONES_URL"] = _omitirUrl == "AREA1_POSTULACIONES_URL" ? null : "http://postulacion.prueba",
                ["AREA3_PROGRAMAS_URL"] = _omitirUrl == "AREA3_PROGRAMAS_URL" ? null : "http://programas.prueba",
                ["AREA5_GESTION_BECAS_URL"] = _omitirUrl == "AREA5_GESTION_BECAS_URL" ? null : "http://gestion.prueba"
            };
            var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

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
                ConsultaDeUsoDePeriodoHttp.ClaveClienteId, ConsultaDeUsoDePeriodoHttp.ClaveClienteSecreto, entorno)
            {
                InnerHandler = new ManejadorFalso(async (solicitud, ct) =>
                {
                    Interlocked.Increment(ref LlamadasDeContacto);
                    Rutas.Add(solicitud.RequestUri!.AbsoluteUri);
                    Autorizaciones.Add(solicitud.Headers.Authorization?.ToString());
                    return await responder(solicitud, ct);
                })
            };
            var http = new HttpClient(manejadorToken, disposeHandler: true)
            {
                Timeout = timeout ?? TimeSpan.FromSeconds(5)
            };
            _desechables.Add(http);

            return new ConsultaDeUsoDePeriodoHttp(http, configuracion, NullLogger<ConsultaDeUsoDePeriodoHttp>.Instance);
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
