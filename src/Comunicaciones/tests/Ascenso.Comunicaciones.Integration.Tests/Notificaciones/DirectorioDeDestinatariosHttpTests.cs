using System.Net;
using System.Net.Http.Json;
using System.Text;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure;
using Ascenso.Comunicaciones.Infrastructure.Autorizacion;
using Ascenso.Comunicaciones.Infrastructure.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Comunicaciones.Integration.Tests.Notificaciones;

/// <summary>
/// Tarea 2.1 / §3.1, §3.2 y §5.2: resolución HTTP de contactos de usuarios internos con JWT M2M de
/// client_credentials, mapeo de tipo, preservación de cuentas inactivas, caché corta con IReloj y fail-closed ante
/// errores o clases aún no implementadas.
/// </summary>
public sealed class DirectorioDeDestinatariosHttpTests
{
    [Fact]
    public async Task Usuario_se_resuelve_por_http_con_token_m2m_y_cache_corta_controlada_por_reloj()
    {
        using var escenario = new Escenario();
        var id = Guid.NewGuid();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(Json(HttpStatusCode.OK,
            new { usuarioId = id, nombre = "Ana Pérez", correo = "ana@prueba.test", activo = false, tipo = "Postulante" })));

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        primero.EsExito.Should().BeTrue();
        primero.Valor.Should().ContainSingle().Which.Should().Be(
            new DestinatarioResuelto(new UsuarioId(id), TipoDeDestinatario.Postulante, "Ana Pérez", "ana@prueba.test"));
        escenario.LlamadasDeContacto.Should().Be(1);
        escenario.LlamadasDeToken.Should().Be(1);
        escenario.Rutas.Should().ContainSingle().Which.Should().Be($"/internos/usuarios/{id}/contacto");
        escenario.Autorizaciones.Should().ContainSingle().Which.Should().Be("Bearer token-1");
        escenario.FormulariosDeToken.Should().ContainSingle().Which
            .Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=comunicaciones-administracion")
            .And.Contain("client_secret=secreto-administracion");

        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));
        segundo.EsExito.Should().BeTrue();
        segundo.Valor.Should().BeEquivalentTo(primero.Valor);
        escenario.LlamadasDeContacto.Should().Be(1);

        escenario.Reloj.Ahora = escenario.Reloj.Ahora.AddSeconds(61);
        var tercero = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));
        tercero.EsExito.Should().BeTrue();
        escenario.LlamadasDeContacto.Should().Be(2);
        escenario.LlamadasDeToken.Should().Be(1);
    }

    [Fact]
    public async Task Cache_desactivada_con_segundos_cero_consulta_siempre()
    {
        using var escenario = new Escenario();
        var id = Guid.NewGuid();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(Json(HttpStatusCode.OK,
            new { usuarioId = id, nombre = "Ana", correo = "ana@prueba.test", activo = true, tipo = "Interno" })),
            cacheSegundos: 0);

        (await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id))).EsExito.Should().BeTrue();
        (await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id))).EsExito.Should().BeTrue();

        escenario.LlamadasDeContacto.Should().Be(2);
    }

    [Theory]
    [InlineData("Postulante", TipoDeDestinatario.Postulante)]
    [InlineData("Becario", TipoDeDestinatario.Becario)]
    [InlineData("BecarioA", TipoDeDestinatario.Becario)]
    [InlineData("Interno", TipoDeDestinatario.Interno)]
    [InlineData("Coordinador", TipoDeDestinatario.Interno)]
    [InlineData(null, TipoDeDestinatario.Interno)]
    public async Task Mapea_el_tipo_del_contacto_y_preserva_activo_false(string? tipo, TipoDeDestinatario esperado)
    {
        using var escenario = new Escenario();
        var directorio = escenario.Crear((request, _, _) =>
        {
            var id = Guid.Parse(request.RequestUri!.AbsolutePath.Split('/')[3]);
            return Task.FromResult(Json(HttpStatusCode.OK,
                new { usuarioId = id, nombre = "Contacto", correo = "contacto@prueba.test", activo = false, tipo }));
        });
        var solicitado = Guid.NewGuid();

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(solicitado));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.Tipo.Should().Be(esperado);
    }

    [Fact]
    public async Task Usuario_inexistente_404_devuelve_lista_vacia_sin_cachear()
    {
        using var escenario = new Escenario();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)),
            cacheSegundos: 60);
        var id = Guid.NewGuid();

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        primero.EsExito.Should().BeTrue();
        primero.Valor.Should().BeEmpty();
        segundo.EsExito.Should().BeTrue();
        segundo.Valor.Should().BeEmpty();
        escenario.LlamadasDeContacto.Should().Be(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Error_http_devuelve_error_de_integracion_sin_cachear(HttpStatusCode estado)
    {
        using var escenario = new Escenario();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(new HttpResponseMessage(estado)),
            cacheSegundos: 60);
        var id = Guid.NewGuid();

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        primero.EsFallo.Should().BeTrue();
        primero.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        segundo.EsFallo.Should().BeTrue();
        segundo.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        escenario.LlamadasDeContacto.Should().Be(2);
    }

    [Fact]
    public async Task Timeout_devuelve_error_de_integracion_sin_cachear()
    {
        using var escenario = new Escenario();
        var id = Guid.NewGuid();
        var directorio = escenario.Crear(async (_, _, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Json(HttpStatusCode.OK, new { usuarioId = id, nombre = "Ana", correo = (string?)null, activo = true, tipo = "Interno" });
        }, cacheSegundos: 60, timeout: TimeSpan.FromMilliseconds(80));

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        primero.EsFallo.Should().BeTrue();
        primero.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        segundo.EsFallo.Should().BeTrue();
        segundo.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        escenario.LlamadasDeContacto.Should().Be(2);
    }

    [Fact]
    public async Task Json_invalido_devuelve_error_de_integracion_sin_cachear()
    {
        using var escenario = new Escenario();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{no-es-json", Encoding.UTF8, "application/json")
        }), cacheSegundos: 60);
        var id = Guid.NewGuid();

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        primero.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        segundo.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        escenario.LlamadasDeContacto.Should().Be(2);
    }

    [Fact]
    public async Task Un_401_invalida_el_token_y_la_siguiente_llamada_obtiene_otro()
    {
        using var escenario = new Escenario();
        var id = Guid.NewGuid();
        var directorio = escenario.Crear((_, numero, _) => Task.FromResult(numero == 1
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : Json(HttpStatusCode.OK, new { usuarioId = id, nombre = "Ana", correo = "ana@prueba.test", activo = true, tipo = "Interno" })),
            cacheSegundos: 60);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        primero.EsFallo.Should().BeTrue();
        segundo.EsExito.Should().BeTrue();
        escenario.LlamadasDeToken.Should().Be(2);
        escenario.Autorizaciones.Should().Equal("Bearer token-1", "Bearer token-2");
    }

    [Fact]
    public async Task Clases_pendientes_devuelven_no_disponible_sin_llamar_http()
    {
        using var escenario = new Escenario();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(Json(HttpStatusCode.OK,
            new { usuarioId = Guid.NewGuid(), nombre = "Nadie", correo = "nadie@prueba.test", activo = true, tipo = "Interno" })));

        var pendientes = new[]
        {
            DestinatarioSolicitado.Postulante(Guid.NewGuid()),
            DestinatarioSolicitado.Becario(Guid.NewGuid()),
            DestinatarioSolicitado.CoordinadorDe(Guid.NewGuid()),
            DestinatarioSolicitado.ConRol("Direccion")
        };

        foreach (var pendiente in pendientes)
        {
            var resultado = await directorio.ResolverAsync(pendiente);
            resultado.EsFallo.Should().BeTrue();
            resultado.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        }

        escenario.LlamadasDeContacto.Should().Be(0);
        escenario.LlamadasDeToken.Should().Be(0);
    }

    [Fact]
    public async Task Sin_credenciales_en_development_deja_pasar_sin_cabecera()
    {
        using var escenario = new Escenario();
        var id = Guid.NewGuid();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(Json(HttpStatusCode.OK,
            new { usuarioId = id, nombre = "Ana", correo = "ana@prueba.test", activo = true, tipo = "Interno" })),
            clientId: null, clientSecret: null, ambiente: "Development");

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        resultado.EsExito.Should().BeTrue();
        escenario.Autorizaciones.Should().ContainSingle().Which.Should().BeNull();
        escenario.LlamadasDeToken.Should().Be(0);
    }

    [Fact]
    public async Task Sin_credenciales_fuera_de_development_falla_sin_llamar_al_contacto()
    {
        using var escenario = new Escenario();
        var id = Guid.NewGuid();
        var directorio = escenario.Crear((_, _, _) => Task.FromResult(Json(HttpStatusCode.OK,
            new { usuarioId = id, nombre = "Ana", correo = "ana@prueba.test", activo = true, tipo = "Interno" })),
            clientId: null, clientSecret: null, ambiente: "Production");

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.Usuario(id));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        escenario.LlamadasDeContacto.Should().Be(0);
        escenario.LlamadasDeToken.Should().Be(0);
    }

    [Fact]
    public void DependencyInjection_prioriza_simulado_luego_http_y_luego_no_disponible()
    {
        using (var simulado = Servicios(new()
               {
                   ["DirectorioDeDestinatarios:UsarSimulado"] = "true",
                   ["COMUNICACIONES_ADMINISTRACION_URL"] = "http://administracion.test",
                   ["Autorizacion:UsarSimulado"] = "true",
                   ["AREA7_AUTORIZACION_URL"] = "http://administracion.test"
               }))
        {
            simulado.GetRequiredService<IDirectorioDeDestinatarios>().Should().BeOfType<DirectorioDeDestinatariosSimulado>();
            simulado.GetRequiredService<IAutorizacion>().Should().BeOfType<AutorizacionSimulada>();
        }

        using (var http = Servicios(new()
               {
                   ["COMUNICACIONES_ADMINISTRACION_URL"] = "http://administracion.test",
                   ["AREA7_AUTORIZACION_URL"] = "http://administracion.test"
               }))
        {
            http.GetRequiredService<IDirectorioDeDestinatarios>().Should().BeOfType<DirectorioDeDestinatariosHttp>();
            http.GetRequiredService<IAutorizacion>().Should().BeOfType<AutorizacionHttp>();
        }

        using (var respaldo = Servicios(new() { ["AREA7_AUTORIZACION_URL"] = "http://administracion.test" }))
        {
            respaldo.GetRequiredService<IDirectorioDeDestinatarios>().Should().BeOfType<DirectorioDeDestinatariosHttp>();
        }

        using (var ninguno = Servicios(new()))
        {
            ninguno.GetRequiredService<IDirectorioDeDestinatarios>().Should().BeOfType<DirectorioDeDestinatariosNoDisponible>();
            ninguno.GetRequiredService<IAutorizacion>().Should().BeOfType<AutorizacionNoDisponible>();
        }
    }

    private static ServiceProvider Servicios(Dictionary<string, string?> extra)
    {
        var valores = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Comunicaciones"] = "Host=localhost;Port=5432;Database=comunicaciones;Username=prueba;Password=prueba",
            ["Hangfire:Habilitado"] = "false"
        };
        foreach (var (clave, valor) in extra) valores[clave] = valor;
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

        var servicios = new ServiceCollection();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddLogging();
        servicios.AddSingleton<IHostEnvironment>(new EntornoDePrueba("Development"));
        servicios.AgregarInfraestructura(configuracion);
        return servicios.BuildServiceProvider();
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private sealed class RelojFalso : IReloj
    {
        public DateTimeOffset Ahora { get; set; } = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class EntornoDePrueba(string ambiente) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = ambiente;
        public string ApplicationName { get; set; } = "Ascenso.Comunicaciones.Integration.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Escenario : IDisposable
    {
        private readonly List<IDisposable> _desechables = new();

        public RelojFalso Reloj { get; } = new();
        public List<string?> Autorizaciones { get; } = new();
        public List<string> Rutas { get; } = new();
        public List<string> FormulariosDeToken { get; } = new();
        public int LlamadasDeToken;
        public int LlamadasDeContacto;

        public DirectorioDeDestinatariosHttp Crear(
            Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> responderContacto,
            string? clientId = "comunicaciones-administracion",
            string? clientSecret = "secreto-administracion",
            string ambiente = "Development",
            int? cacheSegundos = null,
            TimeSpan? timeout = null)
        {
            var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["KEYCLOAK_URL"] = "http://keycloak.prueba",
                ["KEYCLOAK_REALM"] = "ascenso",
                ["COMUNICACIONES_ADMINISTRACION_CLIENT_ID"] = clientId,
                ["COMUNICACIONES_ADMINISTRACION_CLIENT_SECRET"] = clientSecret,
                ["COMUNICACIONES_ADMINISTRACION_URL"] = "http://administracion.prueba",
                ["DirectorioDeDestinatarios:CacheSegundos"] = cacheSegundos?.ToString()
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
                "COMUNICACIONES_ADMINISTRACION_CLIENT_ID", "COMUNICACIONES_ADMINISTRACION_CLIENT_SECRET", entorno)
            {
                InnerHandler = new ManejadorFalso(async (solicitud, ct) =>
                {
                    var numero = Interlocked.Increment(ref LlamadasDeContacto);
                    Rutas.Add(solicitud.RequestUri!.PathAndQuery);
                    Autorizaciones.Add(solicitud.Headers.Authorization?.ToString());
                    return await responderContacto(solicitud, numero, ct);
                })
            };
            var http = new HttpClient(manejadorToken, disposeHandler: true)
            {
                BaseAddress = new Uri("http://administracion.prueba/"),
                Timeout = timeout ?? TimeSpan.FromSeconds(5)
            };
            _desechables.Add(http);

            return new DirectorioDeDestinatariosHttp(http, Reloj, configuracion,
                NullLogger<DirectorioDeDestinatariosHttp>.Instance);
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
