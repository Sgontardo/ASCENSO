using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Postulaciones;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Integration.Tests.Postulaciones;

public sealed class ContratoDeCompletitudTests
{
    [Fact]
    public async Task LosAdaptadoresEnvíanElTokenYLeenLaListaYElExpediente()
    {
        var ciclo = Guid.NewGuid();
        var postulacion = Guid.NewGuid();
        using var autoridad = new Servidor(async solicitud =>
        {
            solicitud.Method.Should().Be(HttpMethod.Post);
            solicitud.RequestUri!.AbsolutePath.Should().Be("/realms/ascenso/protocol/openid-connect/token");
            var formulario = await solicitud.Content!.ReadAsStringAsync();
            formulario.Should().Contain("grant_type=client_credentials").And.Contain("client_id=evaluacion");
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "token-de-prueba" }) };
        });
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.test/realms/ascenso",
            ["EVALUACION_POSTULACIONES_CLIENT_ID"] = "evaluacion",
            ["EVALUACION_POSTULACIONES_CLIENT_SECRET"] = "secreto-de-prueba"
        }).Build();
        var servidor = new Servidor(solicitud =>
        {
            solicitud.Headers.Authorization.Should().NotBeNull();
            solicitud.Headers.Authorization!.Scheme.Should().Be("Bearer");
            solicitud.Headers.Authorization.Parameter.Should().Be("token-de-prueba");
            if (solicitud.RequestUri!.PathAndQuery == $"/ciclos/{ciclo}/postulaciones?estado=EnEvaluacion")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[]
                {
                    new { id = postulacion, postulanteId = Guid.NewGuid(), cicloId = ciclo, programaId = Guid.NewGuid(),
                        nombreDelPostulante = "V-12345678", recibidaEn = DateTimeOffset.UtcNow, universidad = "UCAB", carrera = "Informática" }
                }) });
            if (solicitud.RequestUri.AbsolutePath == $"/postulaciones/{postulacion}/expediente")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
                {
                    datos = new[] { new { nombre = "Universidad", valor = "UCAB" } },
                    documentos = new[] { new { nombre = "Constancia.pdf", tipo = "ConstanciaAcademica", enlace = "https://archivos.test/constancia" } }
                }) });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        using var cliente = new HttpClient(new AutenticacionDePostulaciones(new Fabrica(autoridad), configuracion)
        {
            InnerHandler = servidor
        }) { BaseAddress = new Uri("https://postulaciones.test") };

        var catalogo = new CatalogoDePostulacionesHttp(cliente);
        var expedientes = new ConsultaDeExpedienteHttp(cliente);
        (await catalogo.ObtenerEnEvaluacion(new CicloId(ciclo))).Should().ContainSingle()
            .Which.PostulacionId.Should().Be(new PostulacionId(postulacion));
        var expediente = await expedientes.Obtener(new PostulacionId(postulacion));
        expediente!.Datos.Should().ContainSingle().Which.Valor.Should().Be("UCAB");
        expediente.Documentos.Should().ContainSingle().Which.Enlace.Should().Be("https://archivos.test/constancia");
        (await expedientes.Obtener(new PostulacionId(Guid.NewGuid()))).Should().BeNull();
    }

    private sealed class Fabrica(HttpMessageHandler autoridad) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(autoridad, disposeHandler: false);
    }

    private sealed class Servidor(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            responder(request);
    }
}
