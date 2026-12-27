using System.Net;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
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

    [Fact]
    public async Task EventosDeBecaApi_ReactivacionSinPeriodoOPredecesor_NoAdelantaCierre()
    {
        await using var api = new ApiDePrueba(_pg);
        using var http = api.ConToken(TokenDeIntegracion());
        await using var db = _pg.CrearContexto();
        var evento = new
        {
            eventoId = Guid.NewGuid(), tipo = "BecaReactivada", origen = "Ascenso.GestionDeBecas",
            ocurridoEn = DateTimeOffset.UtcNow, contenido = new
            {
                becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = Guid.NewGuid(), programaId = Guid.NewGuid(),
                periodoAcademicoId = Guid.NewGuid(), periodoVigente = "2026-2", versionDeEstado = 5,
                versionFinancieraAnterior = 3, instante = DateTimeOffset.UtcNow
            }
        };
        var incompleto = evento with { contenido = evento.contenido with { periodoAcademicoId = Guid.Empty } };
        (await http.PostAsJsonAsync("/internos/eventos", incompleto, Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await http.PostAsJsonAsync("/internos/eventos", evento, Ct)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await db.EventosProcesados.AnyAsync(x => x.EventoId == evento.eventoId)).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pendiente_sobrevive_al_reinicio_y_se_aplica_una_vez(bool fallaAlGuardar)
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var evento = Guid.NewGuid();
        var dbInicio = _pg.CrearContexto();
        await using var db = dbInicio;
        var sobre = new
        {
            eventoId = evento, tipo = "BecaSuspendida", origen = "Ascenso.GestionDeBecas",
            ocurridoEn = DateTimeOffset.UtcNow, contenido = new
            {
                becaId = beca, becarioId = becario, personaId = Guid.NewGuid(), programaId = Guid.NewGuid(),
                suspensionId = Guid.NewGuid(), tipo = "PorIncumplimientoORevision", motivo = "Revisión",
                accionEsperada = "Entregar informe", revisionIndefinida = true, versionDeEstado = 3,
                versionFinancieraAnterior = 2, instante = DateTimeOffset.UtcNow
            }
        };
        await using (var antes = new ApiDePrueba(_pg))
        {
            using var http = antes.ConToken(TokenDeIntegracion());
            (await http.PostAsJsonAsync("/internos/eventos", Sobre(Guid.NewGuid(), "BecaOtorgada",
                Otorgada(beca, becario)), Ct)).StatusCode.Should().Be(HttpStatusCode.Accepted);
            if (fallaAlGuardar)
            {
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE desembolsos.suspensiones_pendientes ADD CONSTRAINT prueba_pendiente CHECK (false) NOT VALID", Ct);
                try
                {
                    var respuesta = await http.PostAsJsonAsync("/internos/eventos", sobre, Ct);
                    ((int)respuesta.StatusCode).Should().BeGreaterThanOrEqualTo(500);
                    (await db.Set<SuspensionPendienteFila>().AnyAsync(x => x.EventoId == evento)).Should().BeFalse();
                }
                finally
                {
                    await db.Database.ExecuteSqlRawAsync("ALTER TABLE desembolsos.suspensiones_pendientes DROP CONSTRAINT prueba_pendiente", Ct);
                }
            }
            (await http.PostAsJsonAsync("/internos/eventos", sobre, Ct)).StatusCode.Should().Be(HttpStatusCode.Accepted);
            (await db.Set<SuspensionPendienteFila>().CountAsync(x => x.EventoId == evento)).Should().Be(1);
            (await db.EventosProcesados.Where(x => x.EventoId == evento).Select(x => x.Manejador).ToListAsync())
                .Should().BeEquivalentTo("revision-por-beca-suspendida");
        }
        await using var despues = new ApiDePrueba(_pg);
        using var reintento = despues.ConToken(TokenDeIntegracion());
        (await reintento.PostAsJsonAsync("/internos/eventos", Sobre(Guid.NewGuid(), "BecaActivada", Activada(beca, 2)), Ct))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await reintento.PostAsJsonAsync("/internos/eventos", sobre, Ct)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await db.Set<SuspensionPendienteFila>().AnyAsync(x => x.EventoId == evento)).Should().BeFalse();
        (await db.EventosProcesados.Where(x => x.EventoId == evento).Select(x => x.Manejador).ToListAsync())
            .Should().BeEquivalentTo("beca-suspendida", "revision-por-beca-suspendida");
        (await db.BecasParaPagos.AsNoTracking().SingleAsync(x => x.BecaId == beca)).VersionFinanciera.Should().Be(3);
    }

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
            "/internos/eventos", Sobre(Guid.NewGuid(), "OtroEvento", new { becaId = Guid.NewGuid() }), Ct);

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
