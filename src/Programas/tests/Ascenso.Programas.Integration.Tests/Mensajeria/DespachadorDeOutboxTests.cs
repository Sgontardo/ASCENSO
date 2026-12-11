using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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

    private async Task<MensajeDeOutbox> PendienteAsync(string tipo = "ProgramaDeBecaAprobado", DateTimeOffset? enviado = null, string? contenido = null)
    {
        var mensaje = new MensajeDeOutbox
        {
            Id = Guid.NewGuid(),
            Tipo = tipo,
            OcurridoEn = Ahora.AddMinutes(-5),
            Correlacion = "traza-1",
            Contenido = contenido ?? "{\"programaId\":\"6f1c2a52-0b7c-4c55-9a85-0f3d3b5f3e11\",\"actorRol\":\"Direccion\"}",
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
    [InlineData("OfertaAceptada", """{"universidadId":"d178c1b1-914f-43c3-a874-74d621a3bf92"}""")]
    [InlineData("CompromisoAprobado", null)]
    public async Task Otorgamiento_UsaJwtSoloParaGestionDeBecas_YConservaElSobre(string tipo, string? contenido)
    {
        var mensaje = await PendienteAsync(tipo, contenido: contenido);
        using var destino = new DestinosDeOtorgamiento();
        using var servicios = ServiciosDeOtorgamiento(destino, $"{DestinoBecas};https://comunicaciones.test/internos/eventos");
        using var alcance = servicios.CreateScope();

        await DespacharAsync(alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>());

        destino.FormulariosDeToken.Should().ContainSingle().Which.Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=programas-becas-pruebas").And.Contain($"client_secret={destino.SecretoDePrueba}");
        var autenticado = destino.Entregas.Should().ContainSingle(e => e.Url.AbsoluteUri == DestinoBecas).Which;
        autenticado.Bearer.Should().Be("jwt-de-gestion-de-becas");
        autenticado.Sobre.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        autenticado.Sobre.GetProperty("tipo").GetString().Should().Be(tipo);
        autenticado.Sobre.GetProperty("origen").GetString().Should().Be("Ascenso.Programas");
        autenticado.Sobre.GetProperty("correlacion").GetString().Should().Be(mensaje.Correlacion);
        autenticado.Sobre.GetProperty("ocurridoEn").GetDateTimeOffset().Should().Be(mensaje.OcurridoEn);
        autenticado.Sobre.GetProperty("contenido").Deserialize<Dictionary<string, string>>().Should()
            .BeEquivalentTo(JsonSerializer.Deserialize<Dictionary<string, string>>(mensaje.Contenido));
        destino.Entregas.Should().ContainSingle(e => e.Url.Host == "comunicaciones.test").Which.Bearer.Should().BeNull();
        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Otorgamiento_SiFallaLaAutenticacionOLaEntrega_ReintentaConElMismoEventoId(bool fallaKeycloak)
    {
        var mensaje = await PendienteAsync("OfertaAceptada");
        var sinDestino = await PendienteAsync();
        using var destino = new DestinosDeOtorgamiento
        {
            RespuestaToken = fallaKeycloak ? HttpStatusCode.Unauthorized : HttpStatusCode.OK,
            RespuestaBecas = fallaKeycloak ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable,
        };
        using var servicios = ServiciosDeOtorgamiento(destino);
        using var alcance = servicios.CreateScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();

        await DespacharAsync(publicador);

        var pendiente = await LeerAsync(mensaje.Id);
        pendiente.EnviadoEn.Should().BeNull();
        pendiente.Intentos.Should().Be(1);
        destino.Entregas.Should().HaveCount(fallaKeycloak ? 0 : 1);
        destino.RespuestaToken = HttpStatusCode.OK;
        destino.RespuestaBecas = HttpStatusCode.OK;

        await DespacharAsync(publicador);

        destino.Entregas.Select(e => e.Sobre.GetProperty("eventoId").GetGuid()).Should().OnlyContain(id => id == mensaje.Id);
        destino.Entregas.Should().HaveCount(fallaKeycloak ? 1 : 2);
        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
        (await LeerAsync(sinDestino.Id)).EnviadoEn.Should().BeNull();
    }

    [Theory]
    [InlineData("OfertaRechazada", 1200)]
    [InlineData("OfertaRechazada", 0)]
    [InlineData("OfertaExpirada", 1200)]
    [InlineData("OfertaExpirada", 0)]
    public async Task LiberacionDeOferta_EvaluacionRecibeElMontoYElJwtDeSuPropioCliente(string tipo, int monto)
    {
        var cicloId = Guid.NewGuid();
        var mensaje = await PendienteAsync(tipo, contenido: JsonSerializer.Serialize(new { cicloId, montoLiberado = monto }));
        using var destino = new DestinosDeOtorgamiento();
        using var servicios = ServiciosDeOtorgamiento(destino, DestinoEvaluacion, habilitarEvaluacion: true);
        using var alcance = servicios.CreateScope();

        await DespacharAsync(alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>());

        destino.FormulariosDeToken.Should().ContainSingle().Which.Should().Contain("client_id=programas-evaluacion-pruebas");
        var entrega = destino.Entregas.Should().ContainSingle().Which;
        entrega.Url.AbsoluteUri.Should().Be(DestinoEvaluacion);
        entrega.Bearer.Should().Be("jwt-de-evaluacion");
        entrega.Sobre.GetProperty("tipo").GetString().Should().Be(tipo);
        entrega.Sobre.GetProperty("contenido").GetProperty("cicloId").GetGuid().Should().Be(cicloId);
        entrega.Sobre.GetProperty("contenido").GetProperty("montoLiberado").GetInt32().Should().Be(monto);
        entrega.Sobre.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
    }

    [Fact]
    public async Task OfertaEmitida_SeEntregaAEvaluacionYPostulacionesConSusPropiosJwt()
    {
        var ofertaId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var mensaje = await PendienteAsync("OfertaEmitida", contenido: JsonSerializer.Serialize(new
        {
            ofertaId, postulacionId, cicloId, programaId = Guid.NewGuid(), postulanteId = Guid.NewGuid()
        }));
        using var destino = new DestinosDeOtorgamiento();
        using var servicios = ServiciosDeOtorgamiento(destino, DestinoEvaluacion,
            habilitarEvaluacion: true, habilitarPostulaciones: true);
        using var alcance = servicios.CreateScope();

        await DespacharAsync(alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>());

        destino.FormulariosDeToken.Select(formulario => formulario.Split('&').Single(x => x.StartsWith("client_id=")))
            .Should().BeEquivalentTo(["client_id=programas-evaluacion-pruebas", "client_id=programas-postulaciones-pruebas"]);
        destino.Entregas.Should().HaveCount(2);
        var evaluacion = destino.Entregas.Should().ContainSingle(e => e.Url.AbsoluteUri == DestinoEvaluacion).Which;
        evaluacion.Bearer.Should().Be("jwt-de-evaluacion");
        evaluacion.Sobre.GetProperty("tipo").GetString().Should().Be("OfertaEmitida");
        evaluacion.Sobre.GetProperty("contenido").GetProperty("postulacionId").GetGuid().Should().Be(postulacionId);
        evaluacion.Sobre.GetProperty("contenido").GetProperty("cicloId").GetGuid().Should().Be(cicloId);
        var postulaciones = destino.Entregas.Should().ContainSingle(e => e.Url.Host == "postulaciones.test").Which;
        postulaciones.Bearer.Should().Be("jwt-de-postulaciones");
        postulaciones.Sobre.GetProperty("contenido").GetProperty("ofertaId").GetGuid().Should().Be(ofertaId);
        destino.Entregas.Should().OnlyContain(e => e.Sobre.GetProperty("eventoId").GetGuid() == mensaje.Id);
        (await LeerAsync(mensaje.Id)).EnviadoEn.Should().Be(Ahora);
    }

    private const string DestinoBecas = "https://gestion-de-becas.test/internos/eventos";
    private const string DestinoEvaluacion = "https://evaluacion.test/internos/eventos";

    private ServiceProvider ServiciosDeOtorgamiento(DestinosDeOtorgamiento destino, string? otrosDestinos = null,
        bool habilitarEvaluacion = false, bool habilitarPostulaciones = false)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Programas"] = _bd.CadenaDeConexion,
            ["PROGRAMAS_CLAVE_CIFRADO"] = BaseDeDatosFixture.ClaveDeCifrado,
            ["Hangfire:Habilitado"] = "false",
            ["KEYCLOAK_URL"] = "https://keycloak.test",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["EVENTOS_DESTINOS"] = otrosDestinos,
            ["PROGRAMAS_GESTION_BECAS_EVENTOS_URL"] = DestinoBecas,
            ["PROGRAMAS_GESTION_BECAS_CLIENT_ID"] = "programas-becas-pruebas",
            ["PROGRAMAS_GESTION_BECAS_CLIENT_SECRET"] = destino.SecretoDePrueba,
            ["PROGRAMAS_EVALUACION_EVENTOS_URL"] = habilitarEvaluacion ? DestinoEvaluacion : null,
            ["PROGRAMAS_EVALUACION_CLIENT_ID"] = "programas-evaluacion-pruebas",
            ["PROGRAMAS_EVALUACION_CLIENT_SECRET"] = destino.SecretoDePrueba,
            ["AREA1_CICLOS_URL"] = habilitarPostulaciones ? "https://postulaciones.test" : null,
            ["PROGRAMAS_POSTULACIONES_CLIENT_ID"] = "programas-postulaciones-pruebas",
            ["PROGRAMAS_POSTULACIONES_CLIENT_SECRET"] = destino.SecretoDePrueba,
        }).Build();
        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(config);
        var clientes = Substitute.For<IHttpClientFactory>();
        clientes.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(destino, disposeHandler: false));
        servicios.AddSingleton(clientes);
        return servicios.BuildServiceProvider();
    }

    private sealed class DestinosDeOtorgamiento : HttpMessageHandler
    {
        public string SecretoDePrueba { get; } = Guid.NewGuid().ToString("N");
        public List<string> FormulariosDeToken { get; } = [];
        public List<(Uri Url, string? Bearer, JsonElement Sobre)> Entregas { get; } = [];
        public HttpStatusCode RespuestaToken { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode RespuestaBecas { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            var url = solicitud.RequestUri!;
            if (url.Host == "keycloak.test")
            {
                url.AbsolutePath.Should().Be("/realms/ascenso/protocol/openid-connect/token");
                var formulario = await solicitud.Content!.ReadAsStringAsync(ct);
                FormulariosDeToken.Add(formulario);
                var token = formulario.Split('&').Single(x => x.StartsWith("client_id=")) switch
                {
                    "client_id=programas-evaluacion-pruebas" => "jwt-de-evaluacion",
                    "client_id=programas-postulaciones-pruebas" => "jwt-de-postulaciones",
                    _ => "jwt-de-gestion-de-becas"
                };
                return new(RespuestaToken) { Content = JsonContent.Create(new { access_token = token }) };
            }

            var sobre = await solicitud.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            var autorizacion = solicitud.Headers.Authorization;
            Entregas.Add((url, autorizacion?.Scheme == "Bearer" ? autorizacion.Parameter : null, sobre));
            return new(url.AbsoluteUri == DestinoBecas ? RespuestaBecas : HttpStatusCode.OK);
        }
    }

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
