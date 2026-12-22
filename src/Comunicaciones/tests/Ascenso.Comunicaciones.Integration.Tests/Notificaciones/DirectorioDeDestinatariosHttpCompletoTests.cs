using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Seguridad;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Comunicaciones.Integration.Tests.Notificaciones;

/// <summary>
/// Tarea 2.2: DirectorioDeDestinatariosHttp completo para Postulante, Becario, TitularDeBeca y CoordinadorDelPrograma,
/// con clientes HTTP por área, caché por (Clase, Id) y resolución local desde proyecciones.
/// </summary>
public sealed class DirectorioDeDestinatariosHttpCompletoTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public DirectorioDeDestinatariosHttpCompletoTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Postulante_Area1RespondeContacto_ResuelveCuentaTipoYCachaPorClase()
    {
        using var escenario = new Escenario();
        var personaId = Guid.NewGuid();
        var cuentaId = Guid.NewGuid();
        var postulaciones = escenario.Cliente("postulaciones.prueba", (solicitud, _) =>
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/personas/{personaId}/contacto");
            return Task.FromResult(Json(HttpStatusCode.OK, new
            {
                personaId, cuentaId, nombre = "Postulante Prueba", correo = "postulante@prueba.test", telefono = "+58 412 0000000"
            }));
        });
        var directorio = escenario.Crear(postulaciones: postulaciones);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(personaId));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(personaId));

        primero.EsExito.Should().BeTrue();
        primero.Valor.Should().ContainSingle().Which.Should().Be(new DestinatarioResuelto(
            new UsuarioId(cuentaId), TipoDeDestinatario.Postulante, "Postulante Prueba", "postulante@prueba.test", "+58 412 0000000"));
        segundo.Valor.Should().BeEquivalentTo(primero.Valor);
        escenario.LlamadasDePostulaciones.Should().Be(1);
    }

    [Fact]
    public async Task Postulante_Area1Responde404_DevuelveListaVaciaSinCachear()
    {
        using var escenario = new Escenario();
        var personaId = Guid.NewGuid();
        var postulaciones = escenario.Cliente("postulaciones.prueba", (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        var directorio = escenario.Crear(postulaciones: postulaciones);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(personaId));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(personaId));

        primero.EsExito.Should().BeTrue();
        primero.Valor.Should().BeEmpty();
        segundo.Valor.Should().BeEmpty();
        escenario.LlamadasDePostulaciones.Should().Be(2);
    }

    [Fact]
    public async Task Postulante_Area1RespondeError_DevuelveNoDisponibleSinCachear()
    {
        using var escenario = new Escenario();
        var personaId = Guid.NewGuid();
        var postulaciones = escenario.Cliente("postulaciones.prueba", (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)));
        var directorio = escenario.Crear(postulaciones: postulaciones);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(personaId));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(personaId));

        primero.EsFallo.Should().BeTrue();
        primero.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        segundo.EsFallo.Should().BeTrue();
        escenario.LlamadasDePostulaciones.Should().Be(2);
    }

    [Fact]
    public async Task Becario_ConExpedienteConocido_MapeaPersonaIdYDevuelveTipoBecario()
    {
        using var escenario = new Escenario();
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var personaId = Guid.NewGuid();
        var cuentaId = Guid.NewGuid();
        await SembrarExpediente(becaId, becarioId, personaId);
        var postulaciones = escenario.Cliente("postulaciones.prueba", (solicitud, _) =>
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/personas/{personaId}/contacto");
            return Task.FromResult(Json(HttpStatusCode.OK, new
            {
                personaId, cuentaId, nombre = "Becaria Prueba", correo = "becaria@prueba.test", telefono = (string?)null
            }));
        });
        var directorio = escenario.Crear(postulaciones: postulaciones, alcances: _api.Services.GetRequiredService<IServiceScopeFactory>());

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.Becario(becarioId));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.Should().Be(new DestinatarioResuelto(
            new UsuarioId(cuentaId), TipoDeDestinatario.Becario, "Becaria Prueba", "becaria@prueba.test"));
    }

    [Fact]
    public async Task Becario_Con404YCuentaDeBecario_UsaRespaldoDeAdministracion()
    {
        using var escenario = new Escenario();
        var becarioId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        await SembrarCuentaDeBecario(becarioId, usuarioId);
        var postulaciones = escenario.Cliente("postulaciones.prueba", (_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        var administracion = escenario.Cliente("administracion.prueba", (solicitud, _) =>
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/usuarios/{usuarioId}/contacto");
            return Task.FromResult(Json(HttpStatusCode.OK, new
            {
                usuarioId, nombre = "Becaria Respaldo", correo = "respaldo@prueba.test", activo = true, tipo = "Becario"
            }));
        });
        var directorio = escenario.Crear(administracion: administracion, postulaciones: postulaciones,
            alcances: _api.Services.GetRequiredService<IServiceScopeFactory>());

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.Becario(becarioId));

        resultado.EsExito.Should().BeTrue();
        var resuelto = resultado.Valor.Should().ContainSingle().Subject;
        resuelto.CuentaId.Should().Be(new UsuarioId(usuarioId));
        resuelto.Tipo.Should().Be(TipoDeDestinatario.Becario);
        resuelto.Correo.Should().Be("respaldo@prueba.test");
        escenario.LlamadasDePostulaciones.Should().Be(1);
        escenario.LlamadasDeAdministracion.Should().Be(1);
    }

    [Fact]
    public async Task TitularDeBeca_ConExpedienteConocido_DelegaEnBecarioYResuelveContacto()
    {
        using var escenario = new Escenario();
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var personaId = Guid.NewGuid();
        var cuentaId = Guid.NewGuid();
        await SembrarExpediente(becaId, becarioId, personaId);
        var postulaciones = escenario.Cliente("postulaciones.prueba", (solicitud, _) =>
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/personas/{personaId}/contacto");
            return Task.FromResult(Json(HttpStatusCode.OK, new
            {
                personaId, cuentaId, nombre = "Titular Prueba", correo = "titular@prueba.test"
            }));
        });
        var directorio = escenario.Crear(postulaciones: postulaciones, alcances: _api.Services.GetRequiredService<IServiceScopeFactory>());

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.TitularDeBeca(becaId));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.CuentaId.Should().Be(new UsuarioId(cuentaId));
        resultado.Valor.Should().ContainSingle().Which.Tipo.Should().Be(TipoDeDestinatario.Becario);
    }

    [Fact]
    public async Task TitularDeBeca_ConBecaVigenteParaPlazos_DelegaEnBecario()
    {
        using var escenario = new Escenario();
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var cuentaId = Guid.NewGuid();
        await SembrarBecaVigente(becaId, becarioId);
        var postulaciones = escenario.Cliente("postulaciones.prueba", (solicitud, _) =>
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/personas/{becarioId}/contacto");
            return Task.FromResult(Json(HttpStatusCode.OK, new
            {
                personaId = becarioId, cuentaId, nombre = "Titular Vigente", correo = "vigente@prueba.test"
            }));
        });
        var directorio = escenario.Crear(postulaciones: postulaciones, alcances: _api.Services.GetRequiredService<IServiceScopeFactory>());

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.TitularDeBeca(becaId));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().ContainSingle().Which.CuentaId.Should().Be(new UsuarioId(cuentaId));
    }

    [Fact]
    public async Task CoordinadorDelPrograma_Area3RespondeResponsables_MapeaInternosYCacha()
    {
        using var escenario = new Escenario();
        var programaId = Guid.NewGuid();
        var usuario1 = Guid.NewGuid();
        var usuario2 = Guid.NewGuid();
        var programas = escenario.Cliente("programas.prueba", (solicitud, _) =>
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/programas/{programaId}/responsables");
            return Task.FromResult(Json(HttpStatusCode.OK, new
            {
                programaId,
                coordinadores = new[]
                {
                    new { usuarioId = usuario1, nombre = "Coordinador Uno", correo = "uno@prueba.test" },
                    new { usuarioId = usuario2, nombre = "Coordinador Dos", correo = "dos@prueba.test" }
                }
            }));
        });
        var directorio = escenario.Crear(programas: programas);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));

        primero.EsExito.Should().BeTrue();
        primero.Valor.Should().BeEquivalentTo(new[]
        {
            new DestinatarioResuelto(new UsuarioId(usuario1), TipoDeDestinatario.Interno, "Coordinador Uno", "uno@prueba.test"),
            new DestinatarioResuelto(new UsuarioId(usuario2), TipoDeDestinatario.Interno, "Coordinador Dos", "dos@prueba.test")
        });
        segundo.Valor.Should().BeEquivalentTo(primero.Valor);
        escenario.LlamadasDeProgramas.Should().Be(1);
    }

    [Fact]
    public async Task CoordinadorDelPrograma_Area3Responde404_DevuelveListaVaciaSinCachear()
    {
        using var escenario = new Escenario();
        var programaId = Guid.NewGuid();
        var programas = escenario.Cliente("programas.prueba", (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        var directorio = escenario.Crear(programas: programas);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));

        primero.EsExito.Should().BeTrue();
        primero.Valor.Should().BeEmpty();
        segundo.Valor.Should().BeEmpty();
        escenario.LlamadasDeProgramas.Should().Be(2);
    }

    [Fact]
    public async Task CoordinadorDelPrograma_Area3RespondeError_DevuelveNoDisponibleSinCachear()
    {
        using var escenario = new Escenario();
        var programaId = Guid.NewGuid();
        var programas = escenario.Cliente("programas.prueba", (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var directorio = escenario.Crear(programas: programas);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));

        primero.EsFallo.Should().BeTrue();
        primero.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        segundo.EsFallo.Should().BeTrue();
        escenario.LlamadasDeProgramas.Should().Be(2);
    }

    [Fact]
    public async Task CoordinadorDelPrograma_Area3Timeout_DevuelveNoDisponibleSinCachear()
    {
        using var escenario = new Escenario();
        var programaId = Guid.NewGuid();
        var programas = escenario.Cliente("programas.prueba", async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Json(HttpStatusCode.OK, new { programaId, coordinadores = Array.Empty<object>() });
        }, timeout: TimeSpan.FromMilliseconds(80));
        var directorio = escenario.Crear(programas: programas);

        var primero = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));
        var segundo = await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId));

        primero.EsFallo.Should().BeTrue();
        primero.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        segundo.EsFallo.Should().BeTrue();
        escenario.LlamadasDeProgramas.Should().Be(2);
    }

    [Fact]
    public async Task Cache_MismaIdEnClasesDistintas_NoSeComparte()
    {
        using var escenario = new Escenario();
        var id = Guid.NewGuid();
        var postulaciones = escenario.Cliente("postulaciones.prueba", (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new
        {
            personaId = id, cuentaId = id, nombre = "Misma Id", correo = "misma@prueba.test", telefono = (string?)null
        })));
        var directorio = escenario.Crear(postulaciones: postulaciones);

        var postulante = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(id));
        var becario = await directorio.ResolverAsync(DestinatarioSolicitado.Becario(id));
        var postulanteOtraVez = await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(id));
        var becarioOtraVez = await directorio.ResolverAsync(DestinatarioSolicitado.Becario(id));

        postulante.Valor.Should().ContainSingle().Which.Tipo.Should().Be(TipoDeDestinatario.Postulante);
        becario.Valor.Should().ContainSingle().Which.Tipo.Should().Be(TipoDeDestinatario.Becario);
        postulanteOtraVez.Valor.Should().ContainSingle().Which.Tipo.Should().Be(TipoDeDestinatario.Postulante);
        becarioOtraVez.Valor.Should().ContainSingle().Which.Tipo.Should().Be(TipoDeDestinatario.Becario);
        escenario.LlamadasDePostulaciones.Should().Be(2);
    }

    [Fact]
    public async Task Rol_Solicitado_DevuelveNoDisponibleSinLlamarHttp()
    {
        using var escenario = new Escenario();
        var admin = escenario.Cliente("administracion.prueba", (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new { usuarioId = Guid.NewGuid() })));
        var postulaciones = escenario.Cliente("postulaciones.prueba", (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new { })));
        var programas = escenario.Cliente("programas.prueba", (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new { })));
        var directorio = escenario.Crear(administracion: admin, postulaciones: postulaciones, programas: programas);

        var resultado = await directorio.ResolverAsync(DestinatarioSolicitado.ConRol("Direccion"));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.DirectorioDeDestinatariosNoDisponible");
        escenario.LlamadasDeAdministracion.Should().Be(0);
        escenario.LlamadasDePostulaciones.Should().Be(0);
        escenario.LlamadasDeProgramas.Should().Be(0);
    }

    [Fact]
    public async Task PostulacionesYProgramas_ConCredencialesM2M_EnvianBearerConSuClientId()
    {
        using var escenario = new Escenario();
        var personaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulaciones = escenario.ClienteConToken("postulaciones.prueba", "COMUNICACIONES_POSTULACIONES_CLIENT_ID",
            "comunicaciones-postulaciones", "secreto-postulaciones", (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new
            {
                personaId, cuentaId = personaId, nombre = "P", correo = "p@prueba.test"
            })));
        var programas = escenario.ClienteConToken("programas.prueba", "COMUNICACIONES_PROGRAMAS_CLIENT_ID",
            "comunicaciones-programas", "secreto-programas", (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new
            {
                programaId, coordinadores = Array.Empty<object>()
            })));
        var directorio = escenario.Crear(postulaciones: postulaciones.Cliente, programas: programas.Cliente);

        (await directorio.ResolverAsync(DestinatarioSolicitado.Postulante(personaId))).EsExito.Should().BeTrue();
        (await directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId))).EsExito.Should().BeTrue();

        escenario.FormulariosDeToken.Should().Contain(f => f.Contains("client_id=comunicaciones-postulaciones")
            && f.Contains("client_secret=secreto-postulaciones"));
        escenario.FormulariosDeToken.Should().Contain(f => f.Contains("client_id=comunicaciones-programas")
            && f.Contains("client_secret=secreto-programas"));
        postulaciones.Autorizaciones.Should().ContainSingle().Which.Should().StartWith("Bearer ");
        programas.Autorizaciones.Should().ContainSingle().Which.Should().StartWith("Bearer ");
    }

    private async Task SembrarExpediente(Guid becaId, Guid becarioId, Guid personaId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        db.Add(new ExpedienteConocido
        {
            Tipo = Ascenso.Comunicaciones.Domain.Consultas.TipoDeExpediente.Beca,
            Id = becaId,
            ProgramaId = Guid.NewGuid(),
            PostulanteId = personaId,
            BecarioId = becarioId
        });
        await db.SaveChangesAsync();
    }

    private async Task SembrarCuentaDeBecario(Guid becarioId, Guid usuarioId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        db.Add(new CuentaDeBecario { BecarioId = becarioId, UsuarioId = usuarioId });
        await db.SaveChangesAsync();
    }

    private async Task SembrarBecaVigente(Guid becaId, Guid becarioId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        db.Add(new BecaVigenteParaPlazos { BecaId = becaId, BecarioId = becarioId, ProgramaId = Guid.NewGuid(), Vigente = true });
        await db.SaveChangesAsync();
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private sealed class ManejadorFalso(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class ClienteConToken
    {
        public required HttpClient Cliente { get; init; }
        public required List<string?> Autorizaciones { get; init; }
    }

    private sealed class Escenario : IDisposable
    {
        private readonly List<IDisposable> _desechables = new();
        public List<string> FormulariosDeToken { get; } = new();
        public int LlamadasDeAdministracion;
        public int LlamadasDePostulaciones;
        public int LlamadasDeProgramas;

        public HttpClient Cliente(string host, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder,
            TimeSpan? timeout = null)
        {
            var cliente = new HttpClient(new ManejadorFalso(async (solicitud, ct) =>
            {
                if (string.Equals(host, "administracion.prueba", StringComparison.OrdinalIgnoreCase))
                    Interlocked.Increment(ref LlamadasDeAdministracion);
                else if (string.Equals(host, "postulaciones.prueba", StringComparison.OrdinalIgnoreCase))
                    Interlocked.Increment(ref LlamadasDePostulaciones);
                else if (string.Equals(host, "programas.prueba", StringComparison.OrdinalIgnoreCase))
                    Interlocked.Increment(ref LlamadasDeProgramas);
                return await responder(solicitud, ct);
            }))
            {
                BaseAddress = new Uri($"http://{host}/"),
                Timeout = timeout ?? TimeSpan.FromSeconds(5)
            };
            _desechables.Add(cliente);
            return cliente;
        }

        public ClienteConToken ClienteConToken(string host, string claveClientId, string? clientId, string? clientSecret,
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["KEYCLOAK_URL"] = "http://keycloak.prueba",
                ["KEYCLOAK_REALM"] = "ascenso",
                [claveClientId] = clientId,
                [claveClientId.Replace("_CLIENT_ID", "_CLIENT_SECRET", StringComparison.Ordinal)] = clientSecret
            }).Build();
            var manejadorDeToken = new ManejadorFalso(async (solicitud, ct) =>
            {
                var formulario = await solicitud.Content!.ReadAsStringAsync(ct);
                lock (FormulariosDeToken) FormulariosDeToken.Add(formulario);
                return Json(HttpStatusCode.OK, new { access_token = $"token-{clientId}", expires_in = 300 });
            });
            var fabrica = Substitute.For<IHttpClientFactory>();
            fabrica.CreateClient(ProveedorDeTokenDeServicio.NombreCliente)
                .Returns(_ => new HttpClient(manejadorDeToken, disposeHandler: false));
            var proveedor = new ProveedorDeTokenDeServicio(fabrica, configuracion);
            _desechables.Add(proveedor);
            _desechables.Add(manejadorDeToken);
            var entorno = Substitute.For<IHostEnvironment>();
            entorno.EnvironmentName.Returns("Development");
            var autorizaciones = new List<string?>();
            var manejadorToken = new ManejadorTokenDeServicio(proveedor, configuracion, claveClientId,
                claveClientId.Replace("_CLIENT_ID", "_CLIENT_SECRET", StringComparison.Ordinal), entorno)
            {
                InnerHandler = new ManejadorFalso(async (solicitud, ct) =>
                {
                    lock (autorizaciones) autorizaciones.Add(solicitud.Headers.Authorization?.ToString());
                    return await responder(solicitud, ct);
                })
            };
            var http = new HttpClient(manejadorToken) { BaseAddress = new Uri($"http://{host}/"), Timeout = TimeSpan.FromSeconds(5) };
            _desechables.Add(http);
            return new ClienteConToken { Cliente = http, Autorizaciones = autorizaciones };
        }

        public DirectorioDeDestinatariosHttp Crear(HttpClient? administracion = null, HttpClient? postulaciones = null,
            HttpClient? programas = null, IServiceScopeFactory? alcances = null, int? cacheSegundos = null)
        {
            if (administracion is null)
                administracion = Cliente("administracion.prueba", (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
            var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DirectorioDeDestinatarios:CacheSegundos"] = (cacheSegundos ?? 60).ToString()
            }).Build();
            var reloj = Substitute.For<IReloj>();
            reloj.Ahora.Returns(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
            return new DirectorioDeDestinatariosHttp(administracion, reloj, configuracion,
                NullLogger<DirectorioDeDestinatariosHttp>.Instance, postulaciones, programas, alcances);
        }

        public void Dispose()
        {
            foreach (var desechable in _desechables) desechable.Dispose();
        }
    }
}
