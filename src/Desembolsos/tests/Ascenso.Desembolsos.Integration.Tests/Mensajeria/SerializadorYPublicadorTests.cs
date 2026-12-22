using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Integration.Tests.Mensajeria;

public class SerializadorYPublicadorTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Los_ids_tipados_se_serializan_como_guid_plano()
    {
        var id = BecarioId.Nuevo();
        var evento = new DatosDePagoRegistrados(id, "7891", false, Ahora);

        var json = JsonSerializer.Serialize(evento, evento.GetType(), OpcionesDeMensajeria.Json);

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("becarioId").GetString().Should().Be(id.Valor.ToString());
        doc.RootElement.GetProperty("ultimosCuatro").GetString().Should().Be("7891");
    }

    [Fact]
    public void Un_guid_plano_se_lee_como_id_tipado()
    {
        var id = BecarioId.Nuevo();

        var leido = JsonSerializer.Deserialize<BecarioId>($"\"{id.Valor}\"", OpcionesDeMensajeria.Json);

        leido.Should().Be(id);
    }

    private sealed class ManejadorFalso : HttpMessageHandler
    {
        public HttpRequestMessage? Peticion { get; private set; }
        public string? Cuerpo { get; private set; }
        public HttpStatusCode Estado { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Peticion = request;
            Cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(Estado);
        }
    }

    private static OutboxFila Mensaje() => new()
    {
        Id = Guid.NewGuid(), TipoEvento = "DatosDePagoRegistrados",
        PayloadJson = "{\"ultimosCuatro\":\"7891\"}", CreadoEn = Ahora
    };

    [Fact]
    public async Task El_publicador_http_envia_el_evento_con_su_envoltorio()
    {
        var manejador = new ManejadorFalso();
        var publicador = new PublicadorDeIntegracionHttp(
            new HttpClient(manejador) { BaseAddress = new Uri("http://area6.test/eventos") });
        var mensaje = Mensaje();

        await publicador.Publicar(mensaje);

        manejador.Peticion!.Method.Should().Be(HttpMethod.Post);
        using var doc = JsonDocument.Parse(manejador.Cuerpo!);
        doc.RootElement.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        doc.RootElement.GetProperty("tipo").GetString().Should().Be("DatosDePagoRegistrados");
        doc.RootElement.GetProperty("origen").GetString().Should().Be("Ascenso.Desembolsos");
        doc.RootElement.GetProperty("contenido").GetProperty("ultimosCuatro").GetString().Should().Be("7891");
    }

    [Fact]
    public async Task El_publicador_http_falla_si_el_destino_no_responde_con_exito()
    {
        var publicador = new PublicadorDeIntegracionHttp(
            new HttpClient(new ManejadorFalso { Estado = HttpStatusCode.ServiceUnavailable })
            { BaseAddress = new Uri("http://area6.test/eventos") });

        var accion = () => publicador.Publicar(Mensaje());

        await accion.Should().ThrowAsync<HttpRequestException>();
    }

    [Theory]
    [InlineData("DesembolsoPagado", 1)]
    [InlineData("DesembolsoDevuelto", 1)]
    [InlineData("DatosDePagoRegistrados", 0)]
    public async Task El_publicador_destina_solo_movimientos_financieros_a_Programas_con_JWT(string tipo, int entregas)
    {
        const string destino = "https://programas.prueba/internos/eventos";
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "https://identidad.prueba",
            ["DESEMBOLSOS_PROGRAMAS_EVENTOS_URL"] = destino,
            ["DESEMBOLSOS_PROGRAMAS_CLIENT_ID"] = "desembolsos",
            ["DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET"] = "secreto-de-prueba",
            ["EVENTOS_DESTINOS"] = destino
        }).Build();
        var manejador = new ProgramasFalso();
        var servicios = new ServiceCollection().AddLogging().AgregarMensajeria(configuracion, "sin-base");
        servicios.AddHttpClient("EventosDeDesembolsosParaProgramas").ConfigurePrimaryHttpMessageHandler(() => manejador);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente).ConfigurePrimaryHttpMessageHandler(() => manejador);
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();
        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();
        var mensaje = Mensaje();
        mensaje.TipoEvento = tipo;

        await publicador.Publicar(mensaje);

        manejador.Eventos.Should().HaveCount(entregas);
        foreach (var evento in manejador.Eventos)
        {
            evento.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
            evento.GetProperty("tipo").GetString().Should().Be(tipo);
        }
    }

    /// <summary>
    /// Un rechazo permanente de Programas no bloquea a los demás destinos (Área 6). Un fallo transitorio o de
    /// autenticación se propaga antes de entregar a los demás, para que el reintento no los duplique.
    /// </summary>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.UnprocessableEntity, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    public async Task Un_rechazo_de_Programas_solo_reintenta_si_es_transitorio(HttpStatusCode respuesta, bool reintenta)
    {
        const string general = "https://comunicaciones.prueba/internos/eventos";
        var (publicador, programas, otros, proveedor) = Publicador(
            "https://programas.prueba/internos/eventos", $"{general};https://programas.prueba/internos/eventos/", respuesta);
        using var _ = proveedor;
        var mensaje = Mensaje();
        mensaje.TipoEvento = "DesembolsoPagado";

        var accion = () => publicador.Publicar(mensaje);

        if (reintenta)
        {
            await accion.Should().ThrowAsync<HttpRequestException>();
            otros.Eventos.Should().BeEmpty();
        }
        else
        {
            await accion.Should().NotThrowAsync();
            otros.Eventos.Should().ContainSingle();
        }
        programas.Eventos.Should().ContainSingle();
        otros.Destinos.Where(d => d != general).Should().BeEmpty();
    }

    private static (IPublicadorDeIntegracion, ProgramasFalso, ProgramasFalso, ServiceProvider) Publicador(
        string destinoProgramas, string destinos, HttpStatusCode respuestaDeProgramas)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "https://identidad.prueba",
            ["DESEMBOLSOS_PROGRAMAS_EVENTOS_URL"] = destinoProgramas,
            ["DESEMBOLSOS_PROGRAMAS_CLIENT_ID"] = "desembolsos",
            ["DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET"] = "secreto-de-prueba",
            ["EVENTOS_DESTINOS"] = destinos
        }).Build();
        var programas = new ProgramasFalso(respuestaDeProgramas);
        var otros = new ProgramasFalso(HttpStatusCode.OK, exigeToken: false);
        var servicios = new ServiceCollection().AddLogging().AgregarMensajeria(configuracion, "sin-base");
        servicios.AddHttpClient("EventosDeDesembolsosParaProgramas").ConfigurePrimaryHttpMessageHandler(() => programas);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente).ConfigurePrimaryHttpMessageHandler(() => programas);
        servicios.AddHttpClient(nameof(PublicadorDeIntegracionHttp)).ConfigurePrimaryHttpMessageHandler(() => otros);
        var proveedor = servicios.BuildServiceProvider();
        return (proveedor.CreateScope().ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>(), programas, otros, proveedor);
    }

    private sealed class ProgramasFalso(HttpStatusCode respuesta = HttpStatusCode.OK, bool exigeToken = true) : HttpMessageHandler
    {
        internal List<JsonElement> Eventos { get; } = [];
        internal List<string> Destinos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.Host == "identidad.prueba")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "servicio" }) };

            request.RequestUri.AbsolutePath.TrimEnd('/').Should().Be("/internos/eventos");
            if (exigeToken)
                request.Headers.Authorization?.Parameter.Should().Be("servicio");
            Destinos.Add(request.RequestUri.AbsoluteUri);
            Eventos.Add(await request.Content!.ReadFromJsonAsync<JsonElement>(ct));
            return new HttpResponseMessage(respuesta);
        }
    }
}
