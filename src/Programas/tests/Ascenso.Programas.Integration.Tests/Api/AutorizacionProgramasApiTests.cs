using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// Autorización dinámica D-A7-08 + 2FA + PersonalInterno + fail-closed 503 + AutorizacionHttp sin caché entre
/// solicitudes en Ascenso.Programas (Tareas 4.1 y 4.2).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class AutorizacionProgramasApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public AutorizacionProgramasApiTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task PersonalInterno_RevocacionYAlcanceEnCaliente_SinNuevoJwt()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync();
        var usuario = Guid.NewGuid();
        _api.ConfigurarAutorizacion(usuario, [PermisosDeProgramas.ConfigurarProgramas], "Programas", [programa.Id]);
        using var cliente = _api.Cliente("PersonalInterno", usuarioId: usuario);
        var ruta = $"/api/programas/{programa.Id}/configuracion";

        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.OK);

        _api.RevocarPermiso(usuario, PermisosDeProgramas.ConfigurarProgramas);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        _api.ConfigurarAutorizacion(usuario, [PermisosDeProgramas.ConfigurarProgramas], "Programas", [Guid.NewGuid()]);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        _api.ConfigurarAutorizacion(usuario, [PermisosDeProgramas.ConfigurarProgramas], "Programas", [programa.Id]);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.OK);

        _api.DesactivarUsuario(usuario);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        _api.RestablecerAutorizacion(usuario);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden,
            "PersonalInterno sin override no tiene permisos base");
    }

    [Fact]
    public async Task PersonalInternoSin2FA_Devuelve403()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync();
        var usuario = Guid.NewGuid();
        _api.ConfigurarAutorizacion(usuario, [PermisosDeProgramas.ConfigurarProgramas], "Todos");
        using var sin2fa = _api.Cliente("PersonalInterno", con2FA: false, usuarioId: usuario);

        (await sin2fa.GetAsync($"/api/programas/{programa.Id}/configuracion"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AutorizacionNoDisponible_Responde503FailClosed()
    {
        using var fabrica = _api.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IAutorizacion>();
                servicios.AddSingleton<IAutorizacion>(new AutorizacionNula());
            }));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token("Direccion"));

        var respuesta = await cliente.GetAsync("/api/programas/pendientes-de-aprobacion");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("Integracion.AutorizacionNoDisponible");
    }

    [Fact]
    public async Task AutorizacionHttp_ComparteConsultaDentroDelRequest_YNoCacheaEntreSolicitudes()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync();
        var usuario = Guid.NewGuid();
        var servidor = new ServidorDeAutorizacion(programa.Id);
        using var fabrica = _api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Autorizacion:UsarSimulado", "false");
            builder.UseSetting("AREA7_AUTORIZACION_URL", "http://administracion.prueba");
            builder.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IHttpClientFactory>();
                servicios.AddSingleton<IHttpClientFactory>(servidor);
            });
        });
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token("Direccion", usuarioId: usuario));
        var ruta = $"/api/programas/{programa.Id}/resumen-de-revision";

        servidor.PermitirAprobar = true;
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.OK);
        servidor.ConsultasDeContexto.Should().Be(1,
            "AutorizacionBehavior y AlcanceDelProgramaBehavior comparten la consulta dentro del mismo request");

        servidor.PermitirAprobar = false;
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        servidor.ConsultasDeContexto.Should().Be(2,
            "la siguiente solicitud consulta de nuevo la autorización (sin caché entre solicitudes, I-T4)");
    }

    [Fact]
    public async Task AutorizacionHttp_404EsInactivo_YFalloDeRedOJsonInvalidoEsNull()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AREA7_AUTORIZACION_URL"] = "http://administracion.prueba"
        }).Build();
        var autorizacion404 = new AutorizacionHttp(new HttpClient(new ManejadorFijo(_ => new HttpResponseMessage(HttpStatusCode.NotFound))), configuracion);
        var contexto = await autorizacion404.ObtenerContextoAsync(Guid.NewGuid());
        contexto.Should().NotBeNull();
        contexto!.Activo.Should().BeFalse();

        var autorizacionCaida = new AutorizacionHttp(
            new HttpClient(new ManejadorFijo(_ => throw new HttpRequestException("caído"))), configuracion);
        (await autorizacionCaida.ObtenerContextoAsync(Guid.NewGuid())).Should().BeNull();

        var autorizacionInvalida = new AutorizacionHttp(new HttpClient(new ManejadorFijo(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{ no-es-json", System.Text.Encoding.UTF8, "application/json")
        })), configuracion);
        (await autorizacionInvalida.ObtenerContextoAsync(Guid.NewGuid())).Should().BeNull();
    }

    private sealed class AutorizacionNula : IAutorizacion
    {
        public Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default)
            => Task.FromResult<ContextoDeAutorizacion?>(null);
    }

    private sealed class ManejadorFijo(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(responder(request));
    }

    private sealed class ServidorDeAutorizacion(Guid programaId) : HttpMessageHandler, IHttpClientFactory
    {
        public bool PermitirAprobar { get; set; }
        public int ConsultasDeContexto { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.AbsolutePath.StartsWith("/internos/autorizacion/contexto/", StringComparison.Ordinal))
            {
                ConsultasDeContexto++;
                var permisos = PermitirAprobar ? new[] { PermisosDeProgramas.AprobarProgramas } : Array.Empty<string>();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new
                    {
                        activo = true,
                        tipo = "Direccion",
                        permisos,
                        alcance = "Programas",
                        programas = new[] { programaId }
                    })
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
