using Ascenso.GestionDeBecas.Infrastructure.Autorizacion;
using Microsoft.Extensions.Configuration;
namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

public class ConflictosDeInteresHttpTests
{
    sealed class Respuesta(string url, string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(url, request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(json) });
        }
    }

    [Theory]
    [InlineData("{}", true)]
    [InlineData("{\"tieneConflicto\":true}", false)]
    public async Task No_asume_ausencia_de_conflicto(string json, bool fallo)
    {
        var actor = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["AREA7_CONFLICTOS_URL"] = "https://admin/api" }).Build();
        using var http = new HttpClient(new Respuesta($"https://admin/api/conflictos-de-interes?declaranteId={actor}&postulanteId={persona}", json));
        var resultado = await new ConflictosDeInteresHttp(http, config).Conflicto(actor, persona, default);
        Assert.Equal(fallo, resultado.EsFallo);
        if (!fallo) Assert.True(resultado.Valor);
    }
}
