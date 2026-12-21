using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Calendario;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace Ascenso.Desembolsos.Integration.Tests.ReportesFinancieros;

public sealed class HardeningDeInfraestructuraTests
{
    [Fact]
    public void Catalogo_configurable_rechaza_duplicados_y_longitudes_invalidas()
    {
        var catalogo = new CatalogoBancario("""{"Entidad de prueba":18}""", false);
        Assert.Equal(18, catalogo.Buscar(" ENTIDAD DE PRUEBA ")!.Longitud);
        Assert.Throws<InvalidOperationException>(() => new CatalogoBancario("""{"ABC":18,"abc":20}""", false));
        Assert.Throws<InvalidOperationException>(() => new CatalogoBancario("""{"ABC":0}""", false));
    }

    [Fact]
    public async Task Programas_registra_un_solo_intento_por_503()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["KEYCLOAK_URL"] = "http://identidad.test";
        config["DESEMBOLSOS_PROGRAMAS_CLIENT_ID"] = "prueba";
        config["DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET"] = "prueba";
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(new HandlerPorUri(req =>
            req.RequestUri!.Host == "identidad.test"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "token" }) }
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));
        var entregas = Substitute.For<IEntregasDeOutbox>();
        var destino = new Uri("http://programas.test/eventos");
        var publicador = new PublicadorParaProgramas(Substitute.For<IPublicadorDeIntegracion>(),
            factory, config, destino, Microsoft.Extensions.Logging.Abstractions.NullLogger<PublicadorParaProgramas>.Instance,
            entregas: entregas);
        var mensaje = new OutboxFila { Id = Guid.NewGuid(), TipoEvento = "DesembolsoPagado" };
        await Assert.ThrowsAsync<HttpRequestException>(() => publicador.Publicar(mensaje));
        await entregas.Received(1).RegistrarFallaAsync(mensaje.Id, destino.AbsoluteUri, Arg.Any<string>(), default);
    }

    [Fact]
    public void ResultadoHttp_mapea_TransitorioAutorizacion_a_503()
    {
        ResultadoHttp.EstadoPara(new Error("Transitorio.Autorizacion", "Área 7 indisponible"))
            .Should().Be(StatusCodes.Status503ServiceUnavailable);
    }

    [Fact]
    public void AgregarRolesDelRealm_ignora_json_malformado_o_estructura_inesperada_sin_lanzar_excepcion()
    {
        var identidad = new ClaimsIdentity([
            new Claim(ClaimsDeAscenso.RolesDelRealm, "{json-invalido"),
            new Claim(ClaimsDeAscenso.RolesDelRealm, "[\"no-es-objeto\"]"),
            new Claim(ClaimsDeAscenso.RolesDelRealm, "{\"roles\":[123,true,\"Direccion\"]}")
        ]);
        var accion = () => ConfiguracionDeSeguridad.AgregarRolesDelRealm(identidad);
        accion.Should().NotThrow();
        identidad.FindAll(ClaimTypes.Role).Select(c => c.Value).Should().Equal("Direccion");
    }

    [Fact]
    public async Task ConsultaDePeriodoAdapter_acepta_estado_Actual_de_Area7_en_activacion_anticipada()
    {
        var id = Guid.NewGuid();
        var handler = new RespuestaFijaHandler(new
        {
            id,
            codigo = "2026-I",
            fechaInicio = new DateOnly(2026, 3, 1),
            fechaFin = new DateOnly(2026, 6, 30),
            estado = "Actual"
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://administracion:8080/") };
        var adapter = new ConsultaDePeriodoAdapter(http);

        var coincide = await adapter.CoincideAsync(
            id, PeriodoAcademico.Crear("2026-I").Valor, new DateOnly(2026, 2, 20), CancellationToken.None);

        coincide.Should().BeTrue();
    }

    [Fact]
    public async Task ProveedorDeTokenDeServicio_cachea_token_entre_invocaciones()
    {
        var contador = 0;
        var handler = new RespuestaFijaHandler(() =>
        {
            Interlocked.Increment(ref contador);
            return new { access_token = $"jwt-servicio-{contador}", expires_in = 300 };
        });
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(ProveedorDeTokenDeServicio.NombreCliente)
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "http://keycloak:8080",
            ["KEYCLOAK_REALM"] = "ascenso"
        }).Build();

        using var proveedor = new ProveedorDeTokenDeServicio(factory, config);
        var t1 = await proveedor.ObtenerAsync("desembolsos-programas", "secreto", CancellationToken.None);
        var t2 = await proveedor.ObtenerAsync("desembolsos-programas", "secreto", CancellationToken.None);

        t1.Parameter.Should().Be("jwt-servicio-1");
        t2.Parameter.Should().Be("jwt-servicio-1");
        contador.Should().Be(1);
        proveedor.Invalidar("desembolsos-programas", t1.Parameter);
        var nuevo = await proveedor.ObtenerAsync("desembolsos-programas", "secreto", default);
        nuevo.Parameter.Should().Be("jwt-servicio-2");
        proveedor.Invalidar("desembolsos-programas", t1.Parameter);
        (await proveedor.ObtenerAsync("desembolsos-programas", "secreto", default)).Should().Be(nuevo);
        contador.Should().Be(2);
    }

    [Fact]
    public async Task ProveedorDeTokenDeServicio_no_cachea_token_sin_vigencia_suficiente()
    {
        var contador = 0;
        var handler = new RespuestaFijaHandler(() => new { access_token = $"jwt-{Interlocked.Increment(ref contador)}", expires_in = 5 });
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(ProveedorDeTokenDeServicio.NombreCliente)
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "http://keycloak:8080",
            ["KEYCLOAK_REALM"] = "ascenso"
        }).Build();

        using var proveedor = new ProveedorDeTokenDeServicio(factory, config);
        var t1 = await proveedor.ObtenerAsync("desembolsos-programas", "secreto", CancellationToken.None);
        var t2 = await proveedor.ObtenerAsync("desembolsos-programas", "secreto", CancellationToken.None);

        t1.Parameter.Should().Be("jwt-1");
        t2.Parameter.Should().Be("jwt-2");
        contador.Should().Be(2);
    }

    [Fact]
    public void ConfiguracionSegura_tolera_cadenas_vacias_y_rechaza_valores_invalidos()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SEGUIMIENTO_SIMULADO"] = "",
            ["AREA3_PROGRAMAS_SIMULADO"] = "   ",
            ["HABILITADO"] = "true",
            ["INVALIDO"] = "quizas"
        }).Build();

        cfg.LeerBooleano("SEGUIMIENTO_SIMULADO").Should().BeFalse();
        cfg.LeerBooleano("AREA3_PROGRAMAS_SIMULADO", porDefecto: true).Should().BeTrue();
        cfg.LeerBooleano("NO_EXISTE").Should().BeFalse();
        cfg.LeerBooleano("HABILITADO").Should().BeTrue();
        var accion = () => cfg.LeerBooleano("INVALIDO");
        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task PublicadorDeIntegracionHttp_aisla_destinos_y_no_duplica_en_reintento()
    {
        var llamadas = new List<(string Uri, string? Tipo)>();
        var fallarSegundo = true;
        var handler = new HandlerPorUriAsync(async req =>
        {
            var u = req.RequestUri!.AbsoluteUri;
            var json = req.Content is null ? null : await req.Content.ReadAsStringAsync();
            string? tipo = null;
            if (!string.IsNullOrEmpty(json))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("tipo", out var prop))
                    tipo = prop.GetString();
            }
            llamadas.Add((u, tipo));
            if (u.Contains("reporteria") && fallarSegundo)
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var entregas = new EntregasEnMemoria();
        using var http = new HttpClient(handler);
        var pub = new PublicadorDeIntegracionHttp(http,
            [new Uri("http://comunicaciones:8080/internos/eventos"), new Uri("http://reporteria:8080/internos/eventos")],
            entregas);
        var msg = new OutboxFila { Id = Guid.NewGuid(), TipoEvento = "DesembolsoPagado", PayloadJson = "{}", CreadoEn = DateTimeOffset.UtcNow };

        await Assert.ThrowsAsync<HttpRequestException>(() => pub.Publicar(msg));
        llamadas.Should().Equal(
            ("http://comunicaciones:8080/internos/eventos", "DesembolsoPagado"),
            ("http://reporteria:8080/internos/eventos", "DesembolsoPagado"));

        fallarSegundo = false;
        await pub.Publicar(msg);
        llamadas.Should().Equal(
            ("http://comunicaciones:8080/internos/eventos", "DesembolsoPagado"),
            ("http://reporteria:8080/internos/eventos", "DesembolsoPagado"),
            ("http://reporteria:8080/internos/eventos", "DesembolsoPagado"),
            ("http://reporteria:8080/internos/eventos", "RegistroDeBitacora"));
    }

    private sealed class HandlerPorUri(Func<HttpRequestMessage, HttpResponseMessage> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(fn(request));
    }

    private sealed class HandlerPorUriAsync(Func<HttpRequestMessage, Task<HttpResponseMessage>> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            fn(request);
    }

    private sealed class EntregasEnMemoria : IEntregasDeOutbox
    {
        private readonly HashSet<(Guid, string)> _completadas = [];
        public Task<bool> YaCompletadoAsync(Guid outboxId, string destino, CancellationToken ct) =>
            Task.FromResult(_completadas.Contains((outboxId, destino)));
        public Task RegistrarEntregaAsync(Guid outboxId, string destino, CancellationToken ct)
        {
            _completadas.Add((outboxId, destino));
            return Task.CompletedTask;
        }
        public Task RegistrarRechazoPermanenteAsync(Guid outboxId, string destino, string error, CancellationToken ct)
        {
            _completadas.Add((outboxId, destino));
            return Task.CompletedTask;
        }
        public Task RegistrarFallaAsync(Guid outboxId, string destino, string error, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class RespuestaFijaHandler : HttpMessageHandler
    {
        private readonly Func<object> _fabrica;
        public RespuestaFijaHandler(object cuerpo) : this(() => cuerpo) { }
        public RespuestaFijaHandler(Func<object> fabrica) => _fabrica = fabrica;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(_fabrica())
            });
    }
}
