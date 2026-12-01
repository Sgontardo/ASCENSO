using System.Net;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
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
    public async Task SinDestinos_SoloQuedaEnElLog_YSeMarcaEnviado()
    {
        var mensaje = await PendienteAsync();

        await DespacharAsync(new PublicadorDeIntegracionEnLog(NullLogger<PublicadorDeIntegracionEnLog>.Instance));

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
