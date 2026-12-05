using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public class EventosDeBecaApiTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public EventosDeBecaApiTests(PostgresFixture pg) => _pg = pg;

    private static string TokenDeIntegracion() =>
        ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Integracion" }, null, identificacion: null, segundoFactor: false);

    private static object Sobre(Guid evento, string tipo, object contenido) => new
    {
        eventoId = evento, tipo, origen = "Ascenso.Seguimiento", ocurridoEn = DateTimeOffset.UtcNow, contenido
    };

    private static object Otorgada(Guid beca, Guid becario) => new
    {
        becaId = beca, ofertaId = Guid.NewGuid(), becarioId = becario, programaId = Guid.NewGuid(),
        universidadId = Guid.NewGuid(), periodo = "2026-1", montoAprobadoDelPeriodo = 1200m,
        duracionEnPeriodos = 4, compromisoExigido = true, versionDeEstado = 1, instante = DateTimeOffset.UtcNow
    };

    private static object Activada(Guid beca, long version) => new
    {
        becaId = beca, periodo = "2026-1", montoAprobadoDelPeriodo = 1200m,
        versionDeEstado = version, instante = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task Otorgada_y_Activada_actualizan_la_replica_y_un_duplicado_no_cambia_nada()
    {
        await using var api = new ApiDePrueba(_pg);
        using var http = api.ConToken(TokenDeIntegracion());
        var beca = Guid.NewGuid();
        var activadaId = Guid.NewGuid();

        (await http.PostAsJsonAsync("/internos/eventos", Sobre(Guid.NewGuid(), "BecaOtorgada", Otorgada(beca, Guid.NewGuid())), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await http.PostAsJsonAsync("/internos/eventos", Sobre(activadaId, "BecaActivada", Activada(beca, 2)), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await http.PostAsJsonAsync("/internos/eventos", Sobre(activadaId, "BecaActivada", Activada(beca, 2)), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);

        await using var db = _pg.CrearContexto();
        var fila = await db.BecasParaPagos.AsNoTracking().SingleAsync(b => b.BecaId == beca, Ct);
        fila.Estado.Should().Be("Activa");
        fila.CompromisoAprobado.Should().BeTrue();
        fila.VersionDeEstado.Should().Be(2);
        fila.Moneda.Should().Be("USD");
        (await db.EventosProcesados.CountAsync(e => e.EventoId == activadaId, Ct)).Should().Be(1);
    }

    [Fact]
    public async Task Un_evento_viejo_con_otro_id_no_cambia_la_replica()
    {
        await using var api = new ApiDePrueba(_pg);
        using var http = api.ConToken(TokenDeIntegracion());
        var beca = Guid.NewGuid();
        await http.PostAsJsonAsync("/internos/eventos", Sobre(Guid.NewGuid(), "BecaOtorgada", Otorgada(beca, Guid.NewGuid())), Ct);
        await http.PostAsJsonAsync("/internos/eventos", Sobre(Guid.NewGuid(), "BecaActivada", Activada(beca, 3)), Ct);

        var respuesta = await http.PostAsJsonAsync(
            "/internos/eventos", Sobre(Guid.NewGuid(), "BecaActivada", Activada(beca, 2)), Ct);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Accepted);
        await using var db = _pg.CrearContexto();
        (await db.BecasParaPagos.AsNoTracking().SingleAsync(b => b.BecaId == beca, Ct))
            .VersionDeEstado.Should().Be(3);
    }

    [Fact]
    public async Task Activada_de_una_beca_desconocida_responde_409_para_que_el_emisor_reintente()
    {
        await using var api = new ApiDePrueba(_pg);
        using var http = api.ConToken(TokenDeIntegracion());

        var respuesta = await http.PostAsJsonAsync(
            "/internos/eventos", Sobre(Guid.NewGuid(), "BecaActivada", Activada(Guid.NewGuid(), 2)), Ct);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Un_tipo_de_evento_desconocido_se_acepta_y_se_ignora()
    {
        await using var api = new ApiDePrueba(_pg);
        using var http = api.ConToken(TokenDeIntegracion());

        var respuesta = await http.PostAsJsonAsync(
            "/internos/eventos", Sobre(Guid.NewGuid(), "BecaSuspendida", new { becaId = Guid.NewGuid() }), Ct);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Contenido_invalido_responde_400()
    {
        await using var api = new ApiDePrueba(_pg);
        using var http = api.ConToken(TokenDeIntegracion());

        var respuesta = await http.PostAsJsonAsync(
            "/internos/eventos", Sobre(Guid.NewGuid(), "BecaActivada", new { becaId = Guid.Empty }), Ct);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Sin_el_rol_Integracion_responde_403_y_sin_token_401()
    {
        await using var api = new ApiDePrueba(_pg);
        var sobre = Sobre(Guid.NewGuid(), "BecaActivada", Activada(Guid.NewGuid(), 2));

        using var becario = api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Becario" }, BecarioId.Nuevo()));
        (await becario.PostAsJsonAsync("/internos/eventos", sobre, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var anonimo = api.CreateClient();
        (await anonimo.PostAsJsonAsync("/internos/eventos", sobre, Ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
