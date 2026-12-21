using NSubstitute;
using System.Text.Json;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

public class ContratoConclusionTests
{
    private sealed class Calendario(Guid id, bool completo) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal($"/api/calendario/periodos/{id}", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = System.Net.Http.Json.JsonContent.Create(new { id, codigo = "2026-1",
                    fechaFin = completo ? "2026-12-31" : null })
            });
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Fecha_oficial_o_indisponible(bool completo)
    {
        var id = Guid.NewGuid();
        var fabrica = NSubstitute.Substitute.For<IHttpClientFactory>();
        using var cliente = new HttpClient(new Calendario(id, completo));
        fabrica.CreateClient(Ascenso.GestionDeBecas.Infrastructure.Calendario.ConsultaDePeriodosHttp.NombreHttpClient).Returns(cliente);
        var config = new Microsoft.Extensions.Configuration.ConfigurationManager();
        config["AREA7_CALENDARIO_URL"] = "http://calendario";
        var consulta = new Ascenso.GestionDeBecas.Infrastructure.Calendario.ConsultaDePeriodosHttp(fabrica, config);
        Assert.Equal(completo ? new DateOnly(2026,12,31) : (DateOnly?)null, await consulta.Obtener(id, default));
    }

    [Fact]
    public void Desembolsos_y_programas_reciben_identidad_instante_y_base_financiera()
    {
        var decision = ContextoDeDecision.Crear(Guid.NewGuid(), "Sistema", DateTimeOffset.UtcNow, "Cierre").Valor;
        var e = new BecaConcluida(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "2026-1", Guid.NewGuid(), CausaDeConclusion.DuracionCumplida, 9, 6, decision);
        var m = new TraductorDeEventosDeOutbox().Traducir(e);
        Assert.Equal("BecaConcluida", m.Tipo);
        Assert.Equal("Ascenso.GestionDeBecas", TraductorDeEventosDeOutbox.OrigenDelServicio);
        var c = JsonSerializer.Deserialize<JsonElement>(m.ContenidoJson);
        Assert.Equal(11, c.EnumerateObject().Count());
        Assert.Equal(e.BecaId, c.GetProperty("becaId").GetGuid());
        Assert.Equal(e.BecarioId, c.GetProperty("becarioId").GetGuid());
        Assert.Equal(e.PersonaId, c.GetProperty("personaId").GetGuid());
        Assert.Equal(e.ProgramaId, c.GetProperty("programaId").GetGuid());
        Assert.Equal(e.PeriodoAcademicoId, c.GetProperty("periodoAcademicoId").GetGuid());
        Assert.Equal(e.Periodo, c.GetProperty("periodo").GetString());
        Assert.Equal("DuracionCumplida", c.GetProperty("causa").GetString());
        Assert.Equal("Cierre", c.GetProperty("motivo").GetString());
        Assert.Equal(9L, c.GetProperty("versionDeEstado").GetInt64());
        Assert.Equal(6L, c.GetProperty("versionFinancieraAnterior").GetInt64());
        Assert.Equal(decision.Instante, c.GetProperty("instante").GetDateTimeOffset());
    }
}
