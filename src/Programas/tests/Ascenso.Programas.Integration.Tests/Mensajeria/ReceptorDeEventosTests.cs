using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Integration.Tests.Api;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Mensajeria;

/// <summary>
/// Cambio técnico, tarea 8.1 (spec "Receptor de eventos idempotente"): POST /internos/eventos acepta el sobre del
/// Área 2 solo con el rol Integracion, descarta duplicados por eventoId y responde 200 a los tipos que no maneja.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ReceptorDeEventosTests : IClassFixture<ApiDePrueba>
{
    private const string Ruta = "/internos/eventos";
    private readonly ApiDePrueba _api;
    private readonly BaseDeDatosFixture _bd;

    public ReceptorDeEventosTests(ApiDePrueba api, BaseDeDatosFixture bd)
    {
        _api = api;
        _bd = bd;
    }

    /// <summary>Manejador de prueba: cuenta cuántas veces se procesa el tipo "EventoDePrueba".</summary>
    private sealed class ManejadorDePrueba : IManejadorDeEventoDeIntegracion
    {
        public int Procesados;
        public string Tipo => "EventoDePrueba";
        public Task ManejarAsync(JsonElement contenido, CancellationToken ct)
        {
            Interlocked.Increment(ref Procesados);
            return Task.CompletedTask;
        }
    }

    private static object Sobre(Guid eventoId, string tipo) => new
    {
        eventoId,
        tipo,
        origen = "Ascenso.Evaluacion",
        ocurridoEn = DateTimeOffset.UtcNow,
        correlacion = "traza-prueba",
        contenido = new { programaId = Guid.NewGuid() }
    };

    private HttpClient ComoIntegracion(ManejadorDePrueba? manejador = null)
    {
        var app = manejador is null ? _api : _api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddSingleton<IManejadorDeEventoDeIntegracion>(manejador)));
        var cliente = app.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("Integracion", con2FA: false));
        return cliente;
    }

    private async Task<int> ProcesadosAsync(Guid eventoId)
    {
        await using var db = new BecasDbContext(_bd.Opciones);
        return await db.EventosProcesados.CountAsync(e => e.EventoId == eventoId);
    }

    [Fact]
    public async Task ConRolIntegracion_200_YQuedaProcesado()
    {
        var manejador = new ManejadorDePrueba();
        var id = Guid.NewGuid();

        var r = await ComoIntegracion(manejador).PostAsJsonAsync(Ruta, Sobre(id, "EventoDePrueba"));

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        manejador.Procesados.Should().Be(1);
        (await ProcesadosAsync(id)).Should().Be(1);
    }

    [Fact]
    public async Task EventoDuplicado_200_SinProcesarloDeNuevo()
    {
        var manejador = new ManejadorDePrueba();
        var cliente = ComoIntegracion(manejador);
        var id = Guid.NewGuid();

        (await cliente.PostAsJsonAsync(Ruta, Sobre(id, "EventoDePrueba"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PostAsJsonAsync(Ruta, Sobre(id, "EventoDePrueba"))).StatusCode.Should().Be(HttpStatusCode.OK);

        manejador.Procesados.Should().Be(1);
        (await ProcesadosAsync(id)).Should().Be(1);
    }

    [Fact]
    public async Task TipoDesconocido_200_YSeRegistraComoProcesado()
    {
        var id = Guid.NewGuid();

        var r = await ComoIntegracion().PostAsJsonAsync(Ruta, Sobre(id, "EventoQueNoManejamos"));

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ProcesadosAsync(id)).Should().Be(1);
    }

    [Fact]
    public async Task Coordinador_403()
    {
        (await _api.Cliente("Coordinador").PostAsJsonAsync(Ruta, Sobre(Guid.NewGuid(), "EventoDePrueba")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SinToken_401()
    {
        (await _api.CreateClient().PostAsJsonAsync(Ruta, Sobre(Guid.NewGuid(), "EventoDePrueba")))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SobreSinEventoIdNiTipo_400()
    {
        (await ComoIntegracion().PostAsJsonAsync(Ruta, new { origen = "Ascenso.Evaluacion" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
