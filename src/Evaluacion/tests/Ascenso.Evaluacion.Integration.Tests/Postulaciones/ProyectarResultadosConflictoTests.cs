using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Postulaciones;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Integration.Tests.Postulaciones;

/// <summary>
/// HU-17 (RF-08, RF-39): cada <c>ConflictoDeInteresDeclarado</c> del comité se propaga a Postulaciones con el
/// sobre común y el JWT <c>ServicioInterno</c> de <see cref="AutenticacionDePostulaciones"/>.
/// </summary>
public sealed class ProyectarResultadosConflictoTests
{
    [Fact]
    public async Task ConflictoDeInteresDeclarado_SeEnviaAutenticadoAlReceptorDePostulaciones()
    {
        var evento = new ConflictoDeInteresDeclarado(
            EvaluacionId.Nuevo(),
            ProgramaId.Nuevo(),
            CicloId.Nuevo(),
            PostulacionId.Nuevo(),
            PostulanteId.Nuevo(),
            UsuarioId.Nuevo(),
            CausaDeConflicto.Parentesco,
            "Familiar directo",
            new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));

        using var autoridad = new Servidor(async solicitud =>
        {
            solicitud.Method.Should().Be(HttpMethod.Post);
            solicitud.RequestUri!.AbsolutePath.Should().Be("/realms/ascenso/protocol/openid-connect/token");
            var formulario = await solicitud.Content!.ReadAsStringAsync();
            formulario.Should().Contain("grant_type=client_credentials").And.Contain("client_id=evaluacion");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = "token-de-postulaciones" })
            };
        });

        using var area1 = new Servidor(async solicitud =>
        {
            solicitud.Method.Should().Be(HttpMethod.Post);
            solicitud.RequestUri!.AbsolutePath.Should().Be("/integracion/eventos/conflictos-de-interes");
            solicitud.Headers.Authorization.Should().NotBeNull();
            solicitud.Headers.Authorization!.Scheme.Should().Be("Bearer");
            solicitud.Headers.Authorization.Parameter.Should().Be("token-de-postulaciones");

            var sobre = await solicitud.Content!.ReadFromJsonAsync<JsonElement>();
            sobre.GetProperty("eventoId").GetGuid().Should().Be(evento.EventoId);
            sobre.GetProperty("tipo").GetString().Should().Be("ConflictoDeInteresDeclarado");
            sobre.GetProperty("ocurridoEn").GetDateTimeOffset().Should().Be(evento.OcurridoEn);
            var contenido = sobre.GetProperty("contenido");
            contenido.GetProperty("evaluadorId").GetGuid().Should().Be(evento.EvaluadorId.Valor);
            contenido.GetProperty("postulanteId").GetGuid().Should().Be(evento.PostulanteId.Valor);
            contenido.GetProperty("postulacionId").GetGuid().Should().Be(evento.PostulacionId.Valor);
            contenido.GetProperty("causa").GetString().Should().Be("Parentesco");
            contenido.GetProperty("explicacion").GetString().Should().Be("Familiar directo");
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.test/realms/ascenso",
            ["EVALUACION_POSTULACIONES_CLIENT_ID"] = "evaluacion",
            ["EVALUACION_POSTULACIONES_CLIENT_SECRET"] = "secreto-de-prueba"
        }).Build();

        using var cliente = new HttpClient(new AutenticacionDePostulaciones(new Fabrica(autoridad), configuracion)
        {
            InnerHandler = area1
        }) { BaseAddress = new Uri("https://postulaciones.test/") };

        var resultado = await new ProyectarResultadosHttp(cliente).Manejar(evento, default);

        resultado.EsExito.Should().BeTrue();
    }

    private sealed class Fabrica(HttpMessageHandler autoridad) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(autoridad, disposeHandler: false);
    }

    private sealed class Servidor(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct) =>
            responder(solicitud);
    }
}
