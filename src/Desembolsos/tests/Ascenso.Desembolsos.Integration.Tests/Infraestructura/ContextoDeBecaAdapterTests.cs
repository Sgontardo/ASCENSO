using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Infrastructure.Revisiones;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

public sealed class ContextoDeBecaAdapterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ContextoDeBecaAdapter_AlConsultarBeca_ResuelveTitularYConsultaServiciosConToken(bool sinPerfil)
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var personaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "https://identidad.example", ["REVISIONES_PROGRAMAS_URL"] = "https://programas.example/",
            ["REVISIONES_POSTULACIONES_URL"] = "https://postulaciones.example",
            ["REVISIONES_GESTION_BECAS_URL"] = "https://gestion.example",
            ["REVISIONES_CLIENT_ID"] = "prueba", ["REVISIONES_CLIENT_SECRET"] = "secreto-de-prueba"
        }).Build();
        var solicitudes = new List<string>();
        using var http = new HttpClient(new ServidorSimulado(request =>
        {
            var ruta = request.RequestUri!.AbsolutePath;
            solicitudes.Add(ruta);
            if (request.Method == HttpMethod.Post)
                return Respuesta(new { access_token = "jwt-de-prueba" });
            Assert.Equal("Bearer jwt-de-prueba", request.Headers.Authorization?.ToString());
            if (ruta == $"/internos/programas/{programaId}/responsable")
                return Respuesta(new { nombre = "Programa", coordinadorId });
            if (ruta == $"/internos/becas/{becaId}/titular")
                return Respuesta(new { personaId, programaId });
            Assert.Equal($"/internos/personas/{personaId}/nombre", ruta);
            return sinPerfil ? new HttpResponseMessage(HttpStatusCode.NotFound) : Respuesta(new { nombre = "Ana Pérez" });
        }));

        var resultado = await new ContextoDeBecaAdapter(http, config).Obtener(becaId, programaId, default);
        Assert.Equal(4, solicitudes.Count);
        Assert.Equal(sinPerfil, resultado.EsFallo);
        if (!sinPerfil)
        {
            Assert.Equal("Ana Pérez", resultado.Valor.NombreDelBecario);
            Assert.Equal(coordinadorId, resultado.Valor.CoordinadorId);
        }
    }

    [Fact]
    public async Task ContextoDeBecaAdapter_ConCredencialesPorDestino_UsaCredencialesSeparadas()
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var personaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "https://identidad.example",
            ["REVISIONES_PROGRAMAS_URL"] = "https://programas.example/",
            ["REVISIONES_GESTION_BECAS_URL"] = "https://gestion.example",
            ["REVISIONES_POSTULACIONES_URL"] = "https://postulaciones.example",
            ["REVISIONES_PROGRAMAS_CLIENT_ID"] = "cli-programas",
            ["REVISIONES_PROGRAMAS_CLIENT_SECRET"] = "sec-programas",
            ["REVISIONES_GESTION_BECAS_CLIENT_ID"] = "cli-gestion",
            ["REVISIONES_GESTION_BECAS_CLIENT_SECRET"] = "sec-gestion",
            ["REVISIONES_POSTULACIONES_CLIENT_ID"] = "cli-postulaciones",
            ["REVISIONES_POSTULACIONES_CLIENT_SECRET"] = "sec-postulaciones"
        }).Build();

        using var http = new HttpClient(new ServidorSimuladoAsync(async request =>
        {
            if (request.Method == HttpMethod.Post)
            {
                var body = await request.Content!.ReadAsStringAsync();
                var cliente = body.Split('&').Single(p => p.StartsWith("client_id=", StringComparison.Ordinal))["client_id=".Length..];
                return Respuesta(new { access_token = $"jwt-{cliente}" });
            }

            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta == $"/internos/programas/{programaId}/responsable")
            {
                Assert.Equal("Bearer jwt-cli-programas", request.Headers.Authorization?.ToString());
                return Respuesta(new { nombre = "Programa", coordinadorId });
            }
            if (ruta == $"/internos/becas/{becaId}/titular")
            {
                Assert.Equal("Bearer jwt-cli-gestion", request.Headers.Authorization?.ToString());
                return Respuesta(new { personaId, programaId });
            }
            Assert.Equal($"/internos/personas/{personaId}/nombre", ruta);
            Assert.Equal("Bearer jwt-cli-postulaciones", request.Headers.Authorization?.ToString());
            return Respuesta(new { nombre = "Ana Pérez" });
        }));

        var resultado = await new ContextoDeBecaAdapter(http, config).Obtener(becaId, programaId, default);
        Assert.True(resultado.EsExito);
        Assert.Equal("Ana Pérez", resultado.Valor.NombreDelBecario);
        Assert.Equal(coordinadorId, resultado.Valor.CoordinadorId);
    }

    private static HttpResponseMessage Respuesta(object contenido) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(contenido) };

    private sealed class ServidorSimulado(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(responder(request));
    }

    private sealed class ServidorSimuladoAsync(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            responder(request);
    }
}
