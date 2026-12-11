using System.Net;
using System.Net.Http.Json;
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

/// <summary>
/// HU-17, HU-20 y HU-24 (RF-08, RF-09, RF-10, RF-37): el publicador decorador entrega con JWT los eventos de
/// otorgamiento al Área 3, deduplica el destino autenticado de <c>EVENTOS_DESTINOS</c> y deja el resto por el
/// publicador base.
/// </summary>
public sealed class PublicadorDeEventosAutenticadosTests
{
    private const string DestinoProgramas = "http://programas:8080/internos/eventos";
    private const string DestinoArea6 = "http://area6:8080/internos/eventos";
    private const string Token = "token-de-programas";

    private static IConfiguration Configuracion(params (string Clave, string? Valor)[] valores)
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
            ["Hangfire:Habilitado"] = "false",
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.test/realms/ascenso",
            ["EVALUACION_PROGRAMAS_CLIENT_ID"] = "evaluacion",
            ["EVALUACION_PROGRAMAS_CLIENT_SECRET"] = "secreto-de-prueba"
        };
        foreach (var (clave, valor) in valores)
            baseDeConfiguracion[clave] = valor;

        return new ConfigurationBuilder().AddInMemoryCollection(baseDeConfiguracion).Build();
    }

    private static ServiceProvider Servicios(Servidor servidor, params (string Clave, string? Valor)[] valores)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AgregarInfraestructura(Configuracion(valores));
        services.RemoveAll<IHttpClientFactory>();
        services.AddSingleton<IHttpClientFactory>(servidor);
        return services.BuildServiceProvider();
    }

    private static MensajeDeOutbox Mensaje(string tipo, string? contenido = null) => new()
    {
        Id = Guid.NewGuid(),
        Tipo = tipo,
        Contenido = contenido ?? """{"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1"}""",
        OcurridoEn = new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero),
        Correlacion = "corr-auth"
    };

    [Theory]
    [InlineData("RankingEmitido")]
    [InlineData("PostulanteDeListaDeEsperaPropuesto")]
    [InlineData("ConflictoDeInteresDeclarado")]
    public async Task PublicaConBearerLosEventosDeOtorgamientoHaciaProgramas(string tipo)
    {
        var servidor = new Servidor();
        using var servicios = Servicios(servidor,
            (PublicadorDeIntegracionHttp.ClaveDestinos, DestinoArea6),
            ("EVALUACION_PROGRAMAS_EVENTOS_URL", DestinoProgramas));

        await servicios.GetRequiredService<IPublicadorDeIntegracion>().Publicar(Mensaje(tipo));

        var haciaProgramas = servidor.Entregas.Where(e => e.Destino.Host == "programas").ToList();
        haciaProgramas.Should().ContainSingle();
        haciaProgramas[0].Destino.AbsolutePath.Should().Be("/internos/eventos");
        haciaProgramas[0].Autorizacion.Should().Be($"Bearer {Token}");
    }

    [Fact]
    public async Task LosEventosQueNoSonDeOtorgamientoNoViajanAlDestinoAutenticado()
    {
        var servidor = new Servidor();
        using var servicios = Servicios(servidor,
            (PublicadorDeIntegracionHttp.ClaveDestinos, DestinoArea6),
            ("EVALUACION_PROGRAMAS_EVENTOS_URL", DestinoProgramas));

        await servicios.GetRequiredService<IPublicadorDeIntegracion>().Publicar(Mensaje("OfertaEmitida"));

        servidor.Solicitudes.Should().NotContain(s => s.Destino.Host == "programas");
        var area6 = servidor.Entregas.Should().ContainSingle().Subject;
        area6.Destino.Host.Should().Be("area6");
        area6.Autorizacion.Should().BeNull();
    }

    [Fact]
    public async Task DeduplicaCuandoLaUrlDeProgramasTambienEstaEnEventosDestinos()
    {
        var servidor = new Servidor();
        using var servicios = Servicios(servidor,
            (PublicadorDeIntegracionHttp.ClaveDestinos, DestinoProgramas),
            ("EVALUACION_PROGRAMAS_EVENTOS_URL", DestinoProgramas));

        await servicios.GetRequiredService<IPublicadorDeIntegracion>().Publicar(Mensaje("RankingEmitido"));

        var entrega = servidor.Entregas.Should().ContainSingle().Subject;
        entrega.Destino.Host.Should().Be("programas");
        entrega.Autorizacion.Should().Be($"Bearer {Token}");
    }

    [Fact]
    public async Task RankingEmitido_ProyectaSeleccionadasComoObjetosHaciaProgramasSinMutarElOutbox()
    {
        var postulacion = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var contenido = $$"""
            {"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","programaId":"8a2c5d10-3b4e-4f61-8c70-00000000c0a1",
             "coordinadorId":"8a2c5d10-3b4e-4f61-8c70-00000000d0a1","ultimaPosicionDentro":1,"cupoUsado":1,
             "presupuestoUsado":100.00,"listaDeEspera":[],"rechazadasPorMinimo":[],"vigenciaListaDeEspera":"2027-01-31",
             "ocurridoEn":"2026-11-28T10:00:00+00:00","seleccionadas":["{{postulacion}}"],
             "detalleSeleccionadas":[{"postulacionId":"{{postulacion}}","postulanteId":"{{postulante}}",
               "nombreDelPostulante":"Ana","identificacion":"V-12345678","universidadId":null,"carreraId":null,
               "periodoAcademicoId":null,"tieneDiscrepancia":false}]}
            """;
        var mensaje = Mensaje("RankingEmitido", contenido);
        var servidor = new Servidor();
        using var servicios = Servicios(servidor,
            (PublicadorDeIntegracionHttp.ClaveDestinos, DestinoArea6),
            ("EVALUACION_PROGRAMAS_EVENTOS_URL", DestinoProgramas));

        await servicios.GetRequiredService<IPublicadorDeIntegracion>().Publicar(mensaje);

        var entrega = servidor.Entregas.Single(e => e.Destino.Host == "programas");
        var sobre = JsonDocument.Parse(entrega.Cuerpo).RootElement.GetProperty("contenido");
        var seleccionadas = sobre.GetProperty("seleccionadas");
        seleccionadas.ValueKind.Should().Be(JsonValueKind.Array);
        var primera = seleccionadas.EnumerateArray().Single();
        primera.GetProperty("postulacionId").GetGuid().Should().Be(postulacion);
        primera.GetProperty("postulanteId").GetGuid().Should().Be(postulante);
        primera.GetProperty("nombreDelPostulante").GetString().Should().Be("Ana");
        primera.GetProperty("identificacion").GetString().Should().Be("V-12345678");
        primera.GetProperty("universidadId").GetGuid().Should().Be(Guid.Empty);
        primera.GetProperty("carreraId").GetGuid().Should().Be(Guid.Empty);
        primera.GetProperty("periodoAcademicoId").GetGuid().Should().Be(Guid.Empty);
        primera.GetProperty("tieneDiscrepancia").GetBoolean().Should().BeFalse();

        // El outbox conserva el contrato retrocompatible: seleccionadas sigue siendo la lista de UUIDs.
        var fuera = JsonDocument.Parse(mensaje.Contenido).RootElement;
        fuera.GetProperty("seleccionadas").EnumerateArray().Single().GetGuid().Should().Be(postulacion);
        mensaje.Contenido.Should().Be(contenido);
    }

    [Fact]
    public async Task PostulanteDeListaDeEsperaPropuesto_EnviaUuidsNoNulosHaciaProgramas()
    {
        var universidad = Guid.NewGuid();
        var contenido = $$"""
            {"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","programaId":"8a2c5d10-3b4e-4f61-8c70-00000000c0a1",
             "postulacionId":"8a2c5d10-3b4e-4f61-8c70-0000000026b1","postulanteId":"8a2c5d10-3b4e-4f61-8c70-0000000026c1",
             "nombreDelPostulante":"Ana","posicion":1,"puntajeConsolidado":90.00,"montoEstimado":1000.00,
             "montoLiberado":1000.00,"motivo":"OfertaExpirada","ocurridoEn":"2026-11-28T10:00:00+00:00",
             "identificacion":"V-12345678","universidadId":"{{universidad}}","carreraId":null,"periodoAcademicoId":null}
            """;
        var servidor = new Servidor();
        using var servicios = Servicios(servidor,
            (PublicadorDeIntegracionHttp.ClaveDestinos, DestinoArea6),
            ("EVALUACION_PROGRAMAS_EVENTOS_URL", DestinoProgramas));

        await servicios.GetRequiredService<IPublicadorDeIntegracion>()
            .Publicar(Mensaje("PostulanteDeListaDeEsperaPropuesto", contenido));

        var entrega = servidor.Entregas.Single(e => e.Destino.Host == "programas");
        var sobre = JsonDocument.Parse(entrega.Cuerpo).RootElement.GetProperty("contenido");
        sobre.GetProperty("identificacion").GetString().Should().Be("V-12345678");
        sobre.GetProperty("universidadId").GetGuid().Should().Be(universidad);
        sobre.GetProperty("carreraId").GetGuid().Should().Be(Guid.Empty);
        sobre.GetProperty("periodoAcademicoId").GetGuid().Should().Be(Guid.Empty);
    }

    /// <summary>Servidor HTTP simulado que entrega el token de Keycloak y registra las solicitudes salientes.</summary>
    internal sealed class Servidor(
        Func<HttpRequestMessage, HttpResponseMessage>? autoridad = null,
        Func<HttpRequestMessage, HttpResponseMessage>? programas = null) : HttpMessageHandler, IHttpClientFactory
    {
        public List<SolicitudRegistrada> Solicitudes { get; } = new();

        public IEnumerable<SolicitudRegistrada> Entregas =>
            Solicitudes.Where(s => s.Destino.AbsolutePath == "/internos/eventos");

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage solicitud, CancellationToken ct)
        {
            var cuerpo = solicitud.Content is null ? string.Empty : await solicitud.Content.ReadAsStringAsync(ct);
            var destino = solicitud.RequestUri!;
            Solicitudes.Add(new SolicitudRegistrada(
                destino, solicitud.Method, solicitud.Headers.Authorization?.ToString(), cuerpo));

            if (destino.AbsolutePath.EndsWith("/protocol/openid-connect/token", StringComparison.Ordinal))
                return autoridad?.Invoke(solicitud) ?? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = Token })
                };

            return programas?.Invoke(solicitud) ?? new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    internal sealed record SolicitudRegistrada(
        Uri Destino, HttpMethod Metodo, string? Autorizacion, string Cuerpo);
}

/// <summary>
/// Integración con el despachador real: si falla el token o Programas rechaza la entrega autenticada, el mensaje
/// del outbox queda pendiente con <c>Intentos</c> incrementado para reintentar el mismo <c>eventoId</c>.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class PublicadorDeEventosAutenticadosOutboxTests
{
    private const string DestinoProgramas = "http://programas:8080/internos/eventos";

    private const string CuerpoDelRanking = """
        {"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","programaId":"8a2c5d10-3b4e-4f61-8c70-00000000c0a1","coordinadorId":"8a2c5d10-3b4e-4f61-8c70-00000000d0a1","ultimaPosicionDentro":1,"cupoUsado":1,"presupuestoUsado":100.00,"seleccionadas":["8a2c5d10-3b4e-4f61-8c70-0000000026b1"],"listaDeEspera":[],"rechazadasPorMinimo":[],"vigenciaListaDeEspera":"2027-01-31","ocurridoEn":"2026-11-28T10:00:00+00:00"}
        """;

    private readonly BaseDeDatosFixture _bd;

    public PublicadorDeEventosAutenticadosOutboxTests(BaseDeDatosFixture bd) => _bd = bd;

    private ServiceProvider Servicios(IHttpClientFactory clientes)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Evaluacion"] = _bd.CadenaDeConexion,
            ["Keycloak:UsarDirectorioSimulado"] = "true",
            ["CatalogoDeCiclos:UsarSimulado"] = "true",
            ["CatalogoDePostulaciones:UsarSimulado"] = "true",
            ["ConsultaDeExpediente:UsarSimulada"] = "true",
            ["CondicionesDelPrograma:UsarSimulado"] = "true",
            ["ConflictosDelCoordinador:UsarSimulado"] = "true",
            ["Hangfire:Habilitado"] = "false",
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.test/realms/ascenso",
            ["EVALUACION_PROGRAMAS_CLIENT_ID"] = "evaluacion",
            ["EVALUACION_PROGRAMAS_CLIENT_SECRET"] = "secreto-de-prueba",
            ["EVALUACION_PROGRAMAS_EVENTOS_URL"] = DestinoProgramas
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        Ascenso.Evaluacion.Application.DependencyInjection.AgregarAplicacion(services);
        services.AgregarInfraestructura(configuracion);
        services.RemoveAll<IHttpClientFactory>();
        services.AddSingleton(clientes);
        return services.BuildServiceProvider();
    }

    private static async Task<Guid> MensajePendiente(ServiceProvider servicios)
    {
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var mensaje = new MensajeDeOutbox
        {
            Id = Guid.NewGuid(),
            Tipo = "RankingEmitido",
            Contenido = CuerpoDelRanking,
            OcurridoEn = DateTimeOffset.UtcNow,
            Correlacion = "corr-auth-outbox"
        };
        db.Outbox.Add(mensaje);
        await db.SaveChangesAsync();
        return mensaje.Id;
    }

    private static async Task<MensajeDeOutbox> MensajeGuardado(ServiceProvider servicios, Guid mensajeId)
    {
        await using var consulta = servicios.CreateAsyncScope();
        return await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Outbox.AsNoTracking().SingleAsync(o => o.Id == mensajeId);
    }

    [Fact]
    public async Task KeycloakSinToken_DejaPendienteElMensaje()
    {
        await using var servicios = Servicios(new PublicadorDeEventosAutenticadosTests.Servidor(
            autoridad: _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var mensajeId = await MensajePendiente(servicios);

        var exito = await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarAsync(mensajeId);

        exito.Should().BeFalse();
        var mensaje = await MensajeGuardado(servicios, mensajeId);
        mensaje.ProcesadoEn.Should().BeNull();
        mensaje.Intentos.Should().Be(1);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ProgramasRechazaLaEntrega_DejaPendienteElMensaje(HttpStatusCode estado)
    {
        await using var servicios = Servicios(new PublicadorDeEventosAutenticadosTests.Servidor(
            programas: _ => new HttpResponseMessage(estado)));
        var mensajeId = await MensajePendiente(servicios);

        var exito = await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarAsync(mensajeId);

        exito.Should().BeFalse();
        var mensaje = await MensajeGuardado(servicios, mensajeId);
        mensaje.ProcesadoEn.Should().BeNull();
        mensaje.Intentos.Should().Be(1);
    }
}
