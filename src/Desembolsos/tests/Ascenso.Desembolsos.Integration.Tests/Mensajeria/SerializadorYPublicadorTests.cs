using System.Net;
using System.Text.Json;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;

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
}
