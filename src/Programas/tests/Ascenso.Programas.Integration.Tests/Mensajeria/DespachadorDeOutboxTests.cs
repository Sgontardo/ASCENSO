using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Programas.Integration.Tests.Mensajeria;

/// <summary>
/// Cambio técnico, tarea 7.4 (spec "Eventos de integración en la misma transacción"): el despachador entrega los
/// mensajes pendientes con el sobre acordado a cada destino de EVENTOS_DESTINOS y reintenta los que fallan.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class DespachadorDeOutboxTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public DespachadorDeOutboxTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _reloj.Ahora.Returns(Ahora);
    }

    public Task InitializeAsync() => _bd.LimpiarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Destino HTTP falso: registra cada solicitud y responde con el código configurado.</summary>
    private sealed class DestinoFalso : HttpMessageHandler
    {
        public List<(Uri Url, JsonElement Cuerpo)> Recibidos { get; } = [];
        public HttpStatusCode Respuesta { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            var cuerpo = JsonDocument.Parse(await solicitud.Content!.ReadAsStringAsync(ct)).RootElement.Clone();
            Recibidos.Add((solicitud.RequestUri!, cuerpo));
            return new HttpResponseMessage(Respuesta);
        }
    }

    private async Task<MensajeDeOutbox> PendienteAsync(string tipo = "ProgramaDeBecaAprobado", DateTimeOffset? enviado = null)
    {
        var mensaje = new MensajeDeOutbox
        {
            Id = Guid.NewGuid(),
            Tipo = tipo,
            OcurridoEn = Ahora.AddMinutes(-5),
            Correlacion = "traza-1",
            Contenido = "{\"programaId\":\"6f1c2a52-0b7c-4c55-9a85-0f3d3b5f3e11\",\"actorRol\":\"Direccion\"}",
            EnviadoEn = enviado
        };
        await using var db = new BecasDbContext(_bd.Opciones);
        db.Outbox.Add(mensaje);
        await db.SaveChangesAsync();
        return mensaje;
    }

    private async Task<MensajeDeOutbox> LeerAsync(Guid id)
    {
        await using var db = new BecasDbContext(_bd.Opciones);
        return await db.Outbox.AsNoTracking().SingleAsync(m => m.Id == id);
    }

    private async Task DespacharAsync(IPublicadorDeIntegracion publicador)
    {
        await using var db = new BecasDbContext(_bd.Opciones);
        await new DespachadorDeOutbox(db, publicador, _reloj, NullLogger<DespachadorDeOutbox>.Instance).DespacharPendientesAsync();
    }

    private static PublicadorDeIntegracionHttp Http(DestinoFalso destino, params string[] urls)
        => new(new HttpClient(destino), urls.Select(u => new Uri(u)).ToList());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OfertaSeEntregaAPostulacionesConIdentidadDeServicioYConservaLosOtrosDestinos(bool otrosConfigurados)
    {
        var ids = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();
        var mensaje = new MensajeDeOutbox { Id = Guid.NewGuid(), Tipo = "OfertaEmitida", OcurridoEn = Ahora,
            Contenido = JsonSerializer.Serialize(new { ofertaId = ids[0], postulacionId = ids[1], programaId = ids[2],
                cicloId = ids[3], postulanteId = ids[4], montoPorPeriodo = 25 }) };
        using var destino = new DestinoDeOferta();
        var clientes = Substitute.For<IHttpClientFactory>();
        clientes.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(destino, disposeHandler: false));
        var otros = Substitute.For<IPublicadorDeIntegracion>();
        otros.TiposConDestino.Returns(otrosConfigurados ? (IReadOnlyCollection<string>?)null : Array.Empty<string>());
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "https://keycloak.test", ["KEYCLOAK_REALM"] = "ascenso",
            ["PROGRAMAS_POSTULACIONES_CLIENT_ID"] = "programas", ["PROGRAMAS_POSTULACIONES_CLIENT_SECRET"] = "de-prueba"
        }).Build();
        var publicador = new PublicadorDeResultadosDePostulacion(otros, clientes, config,
            new Uri("https://postulaciones.test/integracion/eventos/resultados-postulacion"));
        var sinDestino = new List<MensajeDeOutbox>();
        if (!otrosConfigurados)
        {
            for (var i = 0; i < DespachadorDeOutbox.LoteMaximo; i++)
                sinDestino.Add(await PendienteAsync());
        }

        await using (var db = new BecasDbContext(_bd.Opciones))
        {
            db.Outbox.Add(mensaje);
            await db.SaveChangesAsync();
        }
        await DespacharAsync(publicador);

        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
        foreach (var pendiente in sinDestino)
            (await LeerAsync(pendiente.Id)).EnviadoEn.Should().BeNull();
        destino.Sobre.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        var contenido = destino.Sobre.GetProperty("contenido");
        contenido.GetProperty("ofertaId").GetGuid().Should().Be(ids[0]);
        contenido.GetProperty("postulanteId").GetGuid().Should().Be(ids[4]);
        contenido.TryGetProperty("montoPorPeriodo", out _).Should().BeFalse();
        await otros.Received(otrosConfigurados ? 1 : 0).Publicar(Arg.Is<MensajeDeOutbox>(m => m.Id == mensaje.Id), Arg.Any<CancellationToken>());
    }

    private sealed class DestinoDeOferta : HttpMessageHandler
    {
        public JsonElement Sobre { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            if (solicitud.RequestUri!.Host == "keycloak.test")
            {
                (await solicitud.Content!.ReadAsStringAsync(ct)).Should().Contain("client_id=programas");
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "token-programas" }) };
            }
            solicitud.RequestUri.AbsolutePath.Should().Be("/integracion/eventos/resultados-postulacion");
            solicitud.Headers.Authorization?.Parameter.Should().Be("token-programas");
            Sobre = await solicitud.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            return new(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task EntregaConElSobreAcordado_ACadaDestino_YLoMarcaEnviado()
    {
        var mensaje = await PendienteAsync();
        var destino = new DestinoFalso();

        await DespacharAsync(Http(destino, "http://comunicaciones/internos/eventos", "http://postulacion/internos/eventos"));

        destino.Recibidos.Select(r => r.Url.Host).Should().Equal("comunicaciones", "postulacion");
        var sobre = destino.Recibidos[0].Cuerpo;
        sobre.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        sobre.GetProperty("tipo").GetString().Should().Be("ProgramaDeBecaAprobado");
        sobre.GetProperty("origen").GetString().Should().Be("Ascenso.Programas");
        sobre.GetProperty("ocurridoEn").GetDateTimeOffset().Should().Be(mensaje.OcurridoEn);
        sobre.GetProperty("correlacion").GetString().Should().Be("traza-1");
        sobre.GetProperty("contenido").GetProperty("actorRol").GetString().Should().Be("Direccion");
        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
    }

    [Fact]
    public async Task DestinoCaido_SiguePendienteConUnIntentoMas_YSeEntregaEnLaSiguienteCorrida()
    {
        var mensaje = await PendienteAsync();
        var destino = new DestinoFalso { Respuesta = HttpStatusCode.InternalServerError };

        await DespacharAsync(Http(destino, "http://comunicaciones/internos/eventos"));

        var fallido = await LeerAsync(mensaje.Id);
        fallido.EnviadoEn.Should().BeNull();
        fallido.Intentos.Should().Be(1);
        fallido.UltimoError.Should().Contain("500");

        destino.Respuesta = HttpStatusCode.OK;
        await DespacharAsync(Http(destino, "http://comunicaciones/internos/eventos"));

        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
    }

    [Fact]
    public async Task LosYaEnviados_NoSeReenvian()
    {
        await PendienteAsync(enviado: Ahora.AddHours(-1));
        var destino = new DestinoFalso();

        await DespacharAsync(Http(destino, "http://comunicaciones/internos/eventos"));

        destino.Recibidos.Should().BeEmpty();
    }

    [Fact]
    public async Task SinDestinos_SiguePendiente_YSeEntregaAlConfigurarUnDestino()
    {
        var mensaje = await PendienteAsync();
        var destino = new DestinoFalso();

        await DespacharAsync(Http(destino));
        await DespacharAsync(Http(destino));

        var pendiente = await LeerAsync(mensaje.Id);
        pendiente.EnviadoEn.Should().BeNull();
        pendiente.Intentos.Should().Be(0);
        pendiente.UltimoError.Should().BeNull();
        destino.Recibidos.Should().BeEmpty();

        var publicador = Http(destino, "http://comunicaciones/internos/eventos");
        await DespacharAsync(publicador);
        await DespacharAsync(publicador);

        destino.Recibidos.Should().ContainSingle().Which.Cuerpo.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
    }

    [Theory]
    [InlineData("http://a/internos/eventos, http://b/internos/eventos", 2)]
    [InlineData("http://a/internos/eventos;http://b/internos/eventos;", 2)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void Destinos_SeLeenDeEventosDestinos(string? valor, int cantidad)
    {
        PublicadorDeIntegracionHttp.DestinosDesde(valor).Should().HaveCount(cantidad);
    }
}
