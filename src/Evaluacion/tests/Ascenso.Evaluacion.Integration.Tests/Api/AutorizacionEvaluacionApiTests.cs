using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Autorización dinámica por permisos D-A7-08, 2FA, PersonalInterno, fail-closed 503, CA-77.7 y CA-77.8
/// (Tareas 4.1 y 4.2).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class AutorizacionEvaluacionApiTests : IDisposable
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private const string MisEvaluaciones = "/api/evaluacion/mis-evaluaciones";

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;

    public AutorizacionEvaluacionApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
    }

    public void Dispose() => _api.Dispose();

    private string Rubrica => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}/rubrica";
    private string Comite => $"/api/evaluacion/programas/{_programa.Valor}/comite";
    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private static object Definicion(decimal umbral = 20m, params (string Nombre, decimal Peso)[] criterios) => new
    {
        criterios = criterios.Select(c => new
        {
            nombre = c.Nombre, descripcion = $"Cómo puntuar {c.Nombre}", peso = c.Peso, minimo = 0m, maximo = 10m
        }),
        umbralDeDiscrepancia = umbral
    };

    private static object Valida() => Definicion(20m, ("Mérito académico", 60m), ("Ensayo", 40m));

    private HttpClient PersonalInterno(Guid usuarioId, bool conSegundoFactor = true) =>
        _api.ConToken(ApiDePrueba.Token(new UsuarioId(usuarioId), ["PersonalInterno"], [_programa], conSegundoFactor));

    [Fact]
    public async Task RevocacionOCambioDeAlcance_SeReflejaEnLaSiguienteSolicitud_SinNuevoJwt()
    {
        var usuarioId = Guid.NewGuid();
        _api.ConfigurarAutorizacion(usuarioId, [PermisosDeEvaluacion.ConfigurarRubrica], "Programas",
            [_programa.Valor]);
        var cliente = PersonalInterno(usuarioId);

        (await cliente.GetAsync(Rubrica)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PutAsJsonAsync(Rubrica, Valida())).StatusCode.Should().Be(HttpStatusCode.OK);

        _api.RevocarPermiso(usuarioId, PermisosDeEvaluacion.ConfigurarRubrica);
        (await cliente.GetAsync(Rubrica)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PutAsJsonAsync(Rubrica, Valida())).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        _api.ConfigurarAutorizacion(usuarioId, [PermisosDeEvaluacion.ConformarComite], "Programas",
            [_programa.Valor]);
        (await cliente.GetAsync(Comite)).StatusCode.Should().Be(HttpStatusCode.OK);

        _api.ConfigurarAutorizacion(usuarioId, [PermisosDeEvaluacion.ConformarComite], "Programas",
            [Guid.NewGuid()]);
        (await cliente.GetAsync(Comite)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        _api.DesactivarUsuario(usuarioId);
        (await cliente.GetAsync(Comite)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PersonalInterno_SinOverrideBase_NoTienePermisos_YConPermisoConfigurarRubrica_Opera()
    {
        var usuarioId = Guid.NewGuid();
        var cliente = PersonalInterno(usuarioId);

        (await cliente.GetAsync(Rubrica)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PutAsJsonAsync(Rubrica, Valida())).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        _api.ConfigurarAutorizacion(usuarioId, [PermisosDeEvaluacion.ConfigurarRubrica], "Programas",
            [_programa.Valor]);
        (await cliente.GetAsync(Rubrica)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PutAsJsonAsync(Rubrica, Valida())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AutorizacionNoDisponible_Responde503FailClosed_SinEjecutarHandler()
    {
        using var fabrica = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IAutorizacion>();
            servicios.AddSingleton<IAutorizacion>(new AutorizacionNula());
        }));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [_programa]));

        var respuesta = await cliente.GetAsync(Rubrica);

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        problema!.Title.Should().Be("Integracion.AutorizacionNoDisponible");
    }

    [Fact]
    public async Task AutorizacionHttp_MemoizaDentroDelRequest_PeroNoCacheaEntreSolicitudes()
    {
        var usuarioId = Guid.NewGuid();
        var servidor = new ServidorDeAutorizacion(_programa);
        using var fabrica = _api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Autorizacion:UsarSimulado", "false");
            builder.UseSetting("AREA7_AUTORIZACION_URL", "http://administracion");
            builder.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IHttpClientFactory>();
                servicios.AddSingleton<IHttpClientFactory>(servidor);
            });
        });
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new UsuarioId(usuarioId), ["Coordinador"], [_programa]));

        servidor.PermitirConfigurarRubrica = true;
        var primera = await cliente.GetAsync(Rubrica);
        primera.StatusCode.Should().Be(HttpStatusCode.OK);
        servidor.ConsultasDeContexto.Should().Be(1,
            "AutorizacionBehavior y AlcanceDelProgramaBehavior comparten la consulta dentro del mismo request");

        servidor.PermitirConfigurarRubrica = false;
        var segunda = await cliente.GetAsync(Rubrica);
        segunda.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        servidor.ConsultasDeContexto.Should().Be(2,
            "la siguiente solicitud consulta de nuevo la autorización (sin caché entre solicitudes, I-T4)");
    }

    [Fact]
    public async Task AutorizacionHttp_404DevuelveContextoInactivo_YFalloDeRedDevuelveNull()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AREA7_AUTORIZACION_URL"] = "http://administracion"
        }).Build();
        var handlerNoEncontrado = new ManejadorFijo(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var autorizacion = new AutorizacionHttp(new HttpClient(handlerNoEncontrado), configuracion);

        var contexto404 = await autorizacion.ObtenerContextoAsync(Guid.NewGuid());

        contexto404.Should().NotBeNull();
        contexto404!.Activo.Should().BeFalse();

        var handlerCaido = new ManejadorFijo(_ => throw new HttpRequestException("caído"));
        var autorizacionCaida = new AutorizacionHttp(new HttpClient(handlerCaido), configuracion);
        var contextoCaido = await autorizacionCaida.ObtenerContextoAsync(Guid.NewGuid());
        contextoCaido.Should().BeNull();

        var handlerInvalido = new ManejadorFijo(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{ no-es-json", System.Text.Encoding.UTF8, "application/json")
        });
        var autorizacionInvalida = new AutorizacionHttp(new HttpClient(handlerInvalido), configuracion);
        (await autorizacionInvalida.ObtenerContextoAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task CA_77_7_EvaluadorSoloAccedeYRegistraSusPropiasEvaluaciones()
    {
        var coordinador = _api.ComoCoordinador(_programa);
        var ana = _bd.Candidato("Ana Evaluadora", TipoDeMiembro.Interno);
        var luis = _bd.Candidato("Luis Evaluador", TipoDeMiembro.Externo);
        (await coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { ana.UsuarioId.Valor, luis.UsuarioId.Valor } })).EnsureSuccessStatusCode();
        (await coordinador.PutAsJsonAsync(Rubrica, Valida())).EnsureSuccessStatusCode();

        var postulacion = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "María Rodríguez");
        var asignacion = await coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
        {
            fechaLimiteDeRevision = DateTimeOffset.UtcNow.AddDays(15),
            asignaciones = new[]
            {
                new
                {
                    postulacionId = postulacion.PostulacionId.Valor,
                    evaluadorIds = new[] { ana.UsuarioId.Valor },
                    justificacion = "Evaluador único autorizado por el comité"
                }
            }
        });
        asignacion.EnsureSuccessStatusCode();
        var evaluacionId = (await asignacion.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!
            .Evaluaciones.Single().EvaluacionId;

        var comoAna = _api.ConToken(ApiDePrueba.Token(ana.UsuarioId, ["MiembroDelComite"], []));
        var comoLuis = _api.ConToken(ApiDePrueba.Token(luis.UsuarioId, ["MiembroDelComite"], []));

        (await comoAna.GetAsync($"{MisEvaluaciones}/{evaluacionId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await comoLuis.GetAsync($"{MisEvaluaciones}/{evaluacionId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await comoLuis.GetAsync($"{MisEvaluaciones}/{evaluacionId}/expediente")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await comoLuis.PutAsJsonAsync($"{MisEvaluaciones}/{evaluacionId}/borrador",
            new { notas = Array.Empty<object>() })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await comoLuis.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacionId}/envio",
            new { notas = Array.Empty<object>() })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await comoLuis.GetAsync($"{MisEvaluaciones}/{Guid.NewGuid()}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var evaluacion = await db.Evaluaciones.AsNoTracking()
            .SingleAsync(e => e.Id == new EvaluacionId(evaluacionId));
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Asignada);
        evaluacion.EvaluadorId.Should().Be(ana.UsuarioId);
    }

    [Fact]
    public async Task CA_77_8_AdministradorFinancieroYPersonalInternoSinPermiso_Reciben403EnRubrica()
    {
        var coordinador = _api.ComoCoordinador(_programa);
        (await coordinador.PutAsJsonAsync(Rubrica, Valida())).EnsureSuccessStatusCode();

        var financiero = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), ["AdministradorFinanciero"], [_programa], conSegundoFactor: true));
        (await financiero.GetAsync(Rubrica)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await financiero.PutAsJsonAsync(Rubrica, Definicion(10m, ("Ensayo", 100m)))).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);

        var personalId = Guid.NewGuid();
        _api.ConfigurarAutorizacion(personalId, ["ProgramarDesembolsos"], "Todos", []);
        var personal = PersonalInterno(personalId);
        (await personal.GetAsync(Rubrica)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await personal.PutAsJsonAsync(Rubrica, Definicion(10m, ("Ensayo", 100m)))).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);

        var rubrica = await coordinador.GetFromJsonAsync<JsonElement>(Rubrica);
        rubrica.GetProperty("criterios").GetArrayLength().Should().Be(2);
        rubrica.GetProperty("umbralDeDiscrepancia").GetDecimal().Should().Be(20m);
    }

    private sealed class AutorizacionNula : IAutorizacion
    {
        public Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default) =>
            Task.FromResult<ContextoDeAutorizacion?>(null);
    }

    private sealed class ManejadorFijo(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(responder(request));
    }

    private sealed class ServidorDeAutorizacion(ProgramaId programa) : HttpMessageHandler, IHttpClientFactory
    {
        public bool PermitirConfigurarRubrica { get; set; }
        public int ConsultasDeContexto { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.AbsolutePath.StartsWith("/internos/autorizacion/contexto/",
                    StringComparison.Ordinal))
            {
                ConsultasDeContexto++;
                var permisos = PermitirConfigurarRubrica
                    ? new[] { PermisosDeEvaluacion.ConfigurarRubrica }
                    : Array.Empty<string>();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new
                    {
                        activo = true,
                        tipo = "Coordinador",
                        permisos,
                        alcance = "Programas",
                        programas = new[] { programa.Valor }
                    })
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
