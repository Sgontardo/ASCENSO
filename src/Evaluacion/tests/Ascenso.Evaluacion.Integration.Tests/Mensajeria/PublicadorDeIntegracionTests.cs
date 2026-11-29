using System.Net;
using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

/// <summary>
/// Publicación de eventos de integración a múltiples destinos (EVENTOS_DESTINOS) con respaldo retrocompatible
/// (EVALUACION_EVENTOS_DESTINO_URL) y modo log cuando no hay destinos (plan de microservicios, criterio 6).
/// </summary>
public sealed class PublicadorDeIntegracionTests
{
    private static IConfiguration Configuracion(params (string Clave, string? Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Clave, v => v.Valor))
            .Build();

    private static MensajeDeOutbox Mensaje(string contenido = """{"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1"}""") => new()
    {
        Id = Guid.NewGuid(),
        Tipo = "OfertaEmitida",
        Contenido = contenido,
        OcurridoEn = new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero),
        Correlacion = "corr-1"
    };

    [Theory]
    [InlineData("http://a:8080/internos/eventos,http://b:8080/internos/eventos")]
    [InlineData("http://a:8080/internos/eventos;http://b:8080/internos/eventos")]
    [InlineData(" http://a:8080/internos/eventos , http://b:8080/internos/eventos ; ")]
    public void DestinosDesde_ParseaVariasUrlsSeparadasPorComaOPuntoYComa(string valor)
    {
        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(Configuracion(
            (PublicadorDeIntegracionHttp.ClaveDestinos, valor)));

        destinos.Select(d => d.ToString()).Should().Equal(
            "http://a:8080/internos/eventos", "http://b:8080/internos/eventos");
    }

    [Fact]
    public void DestinosDesde_SinEventosDestinos_UsaElRespaldoDeEvaluacion()
    {
        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(Configuracion(
            (PublicadorDeIntegracionHttp.ClaveDestinos, ""),
            (DependencyInjection.ClaveDestinoDeEventos, "http://area6:8080/internos/eventos")));

        destinos.Select(d => d.ToString()).Should().Equal("http://area6:8080/internos/eventos");
    }

    [Fact]
    public void DestinosDesde_SinNingunDestino_QuedaVacio()
    {
        PublicadorDeIntegracionHttp.DestinosDesde(Configuracion(
            (PublicadorDeIntegracionHttp.ClaveDestinos, " "),
            (DependencyInjection.ClaveDestinoDeEventos, null))).Should().BeEmpty();
    }

    [Fact]
    public async Task Publicar_EnviaElSobreComunATodosLosDestinos()
    {
        var manejador = new ManejadorDeHttpFalso(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var destinos = new[]
        {
            new Uri("http://a:8080/internos/eventos"),
            new Uri("http://b:8080/internos/eventos")
        };
        var publicador = new PublicadorDeIntegracionHttp(new HttpClient(manejador), destinos);
        var mensaje = Mensaje();

        await publicador.Publicar(mensaje);

        manejador.Solicitudes.Select(s => s.Destino.ToString()).Should().Equal(
            "http://a:8080/internos/eventos", "http://b:8080/internos/eventos");
        foreach (var solicitud in manejador.Solicitudes)
        {
            solicitud.Metodo.Should().Be(HttpMethod.Post);
            using var sobre = JsonDocument.Parse(solicitud.Cuerpo);
            var raiz = sobre.RootElement;
            raiz.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
            raiz.GetProperty("tipo").GetString().Should().Be(mensaje.Tipo);
            raiz.GetProperty("origen").GetString().Should().Be("Ascenso.Evaluacion");
            raiz.GetProperty("ocurridoEn").GetDateTimeOffset().Should().Be(mensaje.OcurridoEn);
            raiz.GetProperty("correlacion").GetString().Should().Be(mensaje.Correlacion);
            raiz.GetProperty("contenido").GetProperty("cicloId").GetGuid()
                .Should().Be(Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026a1"));
        }
    }

    [Fact]
    public async Task Publicar_SiUnDestinoFalla_LanzaParaQueElOutboxReintente()
    {
        var manejador = new ManejadorDeHttpFalso(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var publicador = new PublicadorDeIntegracionHttp(
            new HttpClient(manejador), new[] { new Uri("http://a:8080/internos/eventos") });

        var publicar = () => publicador.Publicar(Mensaje());

        await publicar.Should().ThrowAsync<HttpRequestException>();
    }

    private static ServiceProvider Servicios(params (string Clave, string? Valor)[] valores)
    {
        var baseDeConfiguracion = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Evaluacion"] = "Host=localhost;Database=evaluacion;Username=x;Password=x",
            ["Keycloak:UsarDirectorioSimulado"] = "true",
            ["CatalogoDeCiclos:UsarSimulado"] = "true",
            ["CatalogoDePostulaciones:UsarSimulado"] = "true",
            ["ConsultaDeExpediente:UsarSimulada"] = "true",
            ["CondicionesDelPrograma:UsarSimulado"] = "true",
            ["ConflictosDelCoordinador:UsarSimulado"] = "true",
            ["Hangfire:Habilitado"] = "false"
        };
        foreach (var (clave, valor) in valores)
            baseDeConfiguracion[clave] = valor;

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(baseDeConfiguracion)
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AgregarInfraestructura(configuracion);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Registro_SinDestinosConfigurados_UsaElPublicadorEnLog()
    {
        using var servicios = Servicios(
            (PublicadorDeIntegracionHttp.ClaveDestinos, null),
            (DependencyInjection.ClaveDestinoDeEventos, null));

        servicios.GetRequiredService<IPublicadorDeIntegracion>()
            .Should().BeOfType<PublicadorDeIntegracionEnLog>();
    }

    [Fact]
    public void Registro_SinEventosDestinos_UsaElRespaldoDeEvaluacionComoDestinoHttp()
    {
        using var servicios = Servicios(
            (PublicadorDeIntegracionHttp.ClaveDestinos, ""),
            (DependencyInjection.ClaveDestinoDeEventos, "http://area6:8080/internos/eventos"));

        var publicador = servicios.GetRequiredService<IPublicadorDeIntegracion>()
            .Should().BeOfType<PublicadorDeIntegracionHttp>().Subject;
        publicador.Destinos.Select(d => d.ToString()).Should().Equal("http://area6:8080/internos/eventos");
    }

    internal sealed class ManejadorDeHttpFalso : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public ManejadorDeHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
            _responder = responder;

        public List<(HttpMethod Metodo, Uri Destino, string Cuerpo)> Solicitudes { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage solicitud, CancellationToken ct)
        {
            var cuerpo = solicitud.Content is null ? string.Empty : await solicitud.Content.ReadAsStringAsync(ct);
            Solicitudes.Add((solicitud.Method, solicitud.RequestUri!, cuerpo));
            return _responder(solicitud);
        }
    }
}

/// <summary>
/// Integración con el despachador real: si un destino responde error, el mensaje del outbox no se marca como
/// procesado y queda pendiente para el siguiente reintento de Hangfire.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class PublicadorDeIntegracionOutboxTests
{
    private const string CuerpoDeEvento = """
        {"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","programaId":"8a2c5d10-3b4e-4f61-8c70-00000000c0a1","cantidadDePostulaciones":1,"ultimaPosicionDentro":1,"cantidadDeDiscrepancias":0,"cantidadDeCasosLimite":0,"ocurridoEn":"2026-11-28T10:00:00+00:00"}
        """;

    private readonly BaseDeDatosFixture _bd;

    public PublicadorDeIntegracionOutboxTests(BaseDeDatosFixture bd) => _bd = bd;

    private ServiceProvider Servicios(HttpMessageHandler manejador) => _bd.CrearServicios(services =>
    {
        services.RemoveAll<IPublicadorDeIntegracion>();
        services.AddSingleton<IPublicadorDeIntegracion>(new PublicadorDeIntegracionHttp(
            new HttpClient(manejador),
            new[]
            {
                new Uri("http://area6:8080/internos/eventos"),
                new Uri("http://area1:8080/internos/eventos")
            }));
    });

    private async Task<Guid> MensajePendiente(ServiceProvider servicios)
    {
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var mensaje = new MensajeDeOutbox
        {
            Id = Guid.NewGuid(),
            Tipo = "RankingConsolidado",
            Contenido = CuerpoDeEvento,
            OcurridoEn = DateTimeOffset.UtcNow,
            Correlacion = "corr-outbox"
        };
        db.Outbox.Add(mensaje);
        await db.SaveChangesAsync();
        return mensaje.Id;
    }

    [Fact]
    public async Task SiUnDestinoDevuelveError_ElMensajeQuedaPendiente()
    {
        // El primer destino responde 200 y el segundo 500: el despacho falla completo y no se marca ProcesadoEn.
        var llamadas = 0;
        var manejador = new PublicadorDeIntegracionTests.ManejadorDeHttpFalso(_ =>
        {
            llamadas++;
            return new HttpResponseMessage(llamadas == 1 ? HttpStatusCode.OK : HttpStatusCode.InternalServerError);
        });
        await using var servicios = Servicios(manejador);
        var mensajeId = await MensajePendiente(servicios);

        var exito = await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarAsync(mensajeId);

        exito.Should().BeFalse();
        await using var consulta = servicios.CreateAsyncScope();
        var mensaje = await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Outbox.AsNoTracking().SingleAsync(o => o.Id == mensajeId);
        mensaje.ProcesadoEn.Should().BeNull();
        mensaje.Intentos.Should().Be(1);
    }
}
