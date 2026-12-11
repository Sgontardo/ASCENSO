using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Ascenso.Evaluacion.Infrastructure.Programas;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Integration.Tests.Identidad;

/// <summary>
/// HU-20 (RF-09, RF-37): la consulta de condiciones de otorgamiento hacia el Área 3 se autentica con
/// <c>client_credentials</c> de Keycloak (rol Integracion) y traduce cualquier fallo a
/// <see cref="RankingErrors.CodigoCondicionesNoDisponibles"/> sin filtrar secretos.
/// </summary>
public sealed class AutenticacionDeServicioTests
{
    private const string PrefijoProgramas = "EVALUACION_PROGRAMAS";
    private const string Secreto = "secreto-de-prueba";

    private static IConfiguration Configuracion(params (string Clave, string? Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Clave, v => v.Valor))
            .Build();

    private static IConfiguration ConfiguracionDeProgramas() => Configuracion(
        ("KEYCLOAK_AUTHORITY", "https://identidad.test/realms/ascenso"),
        ($"{PrefijoProgramas}_CLIENT_ID", "evaluacion"),
        ($"{PrefijoProgramas}_CLIENT_SECRET", Secreto));

    private static HttpClient ClienteAutenticado(
        HttpMessageHandler autoridad, HttpMessageHandler area3, IConfiguration configuracion)
    {
        var handler = new AutenticacionDeServicioHandler(
            new Fabrica(autoridad), configuracion, PrefijoProgramas, "Programas")
        {
            InnerHandler = area3
        };
        return new HttpClient(handler) { BaseAddress = new Uri("http://area3.test/") };
    }

    [Fact]
    public async Task ConsultaDeCondiciones_SolicitaTokenClientCredentialsYAdjuntaBearerAlPost()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = CicloId.Nuevo();
        var postulacion = PostulacionId.Nuevo();

        using var autoridad = new Servidor(async solicitud =>
        {
            solicitud.Method.Should().Be(HttpMethod.Post);
            solicitud.RequestUri!.AbsolutePath.Should().Be("/realms/ascenso/protocol/openid-connect/token");
            var formulario = await solicitud.Content!.ReadAsStringAsync();
            formulario.Should().Contain("grant_type=client_credentials")
                .And.Contain("client_id=evaluacion")
                .And.Contain($"client_secret={Secreto}");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = "token-de-programas" })
            };
        });

        using var area3 = new Servidor(solicitud =>
        {
            solicitud.Method.Should().Be(HttpMethod.Post);
            solicitud.RequestUri!.AbsolutePath.Should().Be(
                $"/programas/{programa.Valor}/ciclos/{ciclo.Valor}/condiciones-de-otorgamiento");
            solicitud.Headers.Authorization.Should().NotBeNull();
            solicitud.Headers.Authorization!.Scheme.Should().Be("Bearer");
            solicitud.Headers.Authorization.Parameter.Should().Be("token-de-programas");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    cupoDelCiclo = 2,
                    presupuestoDisponible = 1500.00m,
                    montosEstimados = new[] { new { postulacionId = postulacion.Valor, montoEstimado = 750.00m } }
                })
            });
        });

        var resultado = await new CondicionesDelProgramaHttp(
                ClienteAutenticado(autoridad, area3, ConfiguracionDeProgramas()))
            .ObtenerDelCiclo(programa, ciclo, [postulacion]);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.CupoDelCiclo.Should().Be(2);
        resultado.Valor.PresupuestoDisponible.Valor.Should().Be(1500.00m);
        resultado.Valor.MontosEstimados[postulacion].Valor.Should().Be(750.00m);
    }

    [Fact]
    public async Task KeycloakRechazaElToken_DevuelveCondicionesNoDisponiblesSinFiltrarElSecreto()
    {
        using var autoridad = new Servidor(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("""{"error":"invalid_client"}""")
        }));
        using var area3 = new Servidor(_ =>
            throw new InvalidOperationException("No debe llamarse al Área 3 sin token."));

        var resultado = await new CondicionesDelProgramaHttp(
                ClienteAutenticado(autoridad, area3, ConfiguracionDeProgramas()))
            .ObtenerDelCiclo(ProgramaId.Nuevo(), CicloId.Nuevo(), [PostulacionId.Nuevo()]);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RankingErrors.CodigoCondicionesNoDisponibles);
        resultado.Error.Descripcion.Should().NotContain(Secreto);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ProgramasRechazaLaCredencial_DevuelveCondicionesNoDisponibles(HttpStatusCode estado)
    {
        using var autoridad = new Servidor(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { access_token = "token-de-programas" })
        }));
        using var area3 = new Servidor(_ => Task.FromResult(new HttpResponseMessage(estado)));

        var resultado = await new CondicionesDelProgramaHttp(
                ClienteAutenticado(autoridad, area3, ConfiguracionDeProgramas()))
            .ObtenerDelCiclo(ProgramaId.Nuevo(), CicloId.Nuevo(), [PostulacionId.Nuevo()]);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RankingErrors.CodigoCondicionesNoDisponibles);
        resultado.Error.Descripcion.Should().NotContain(Secreto);
    }

    [Fact]
    public async Task CondicionesSimuladas_SiguenOperativasSinKeycloakNiCredenciales()
    {
        var ciclo = CicloId.Nuevo();
        var postulacion = PostulacionId.Nuevo();
        var simulado = CondicionesDelProgramaSimulado.Desde(Configuracion(
            ("CondicionesDelProgramaSimulado:Ciclos:0:CicloId", ciclo.Valor.ToString()),
            ("CondicionesDelProgramaSimulado:Ciclos:0:CupoDelCiclo", "1"),
            ("CondicionesDelProgramaSimulado:Ciclos:0:PresupuestoDisponible", "1000.00"),
            ("CondicionesDelProgramaSimulado:Ciclos:0:MontoEstimadoPorDefecto", "600.00")));

        var resultado = await simulado.ObtenerDelCiclo(ProgramaId.Nuevo(), ciclo, [postulacion]);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.CupoDelCiclo.Should().Be(1);
        resultado.Valor.MontosEstimados[postulacion].Valor.Should().Be(600.00m);
    }

    private sealed class Fabrica(HttpMessageHandler autoridad) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(autoridad, disposeHandler: false);
    }

    private sealed class Servidor : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _responder;

        public Servidor(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct) =>
            _responder(solicitud);
    }
}
