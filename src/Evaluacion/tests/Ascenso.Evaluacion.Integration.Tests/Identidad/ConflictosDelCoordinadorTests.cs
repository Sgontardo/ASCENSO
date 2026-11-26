using System.Net;
using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Identidad;

/// <summary>
/// HU-22: adaptador ACL de conflictos del Coordinador (Área 7) con contrato HTTP provisional, simulado explícito y
/// fallo cerrado sin configuración (D-A2-08).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class ConflictosDelCoordinadorTests
{
    private readonly BaseDeDatosFixture _bd;

    public ConflictosDelCoordinadorTests(BaseDeDatosFixture bd) => _bd = bd;

    private static HttpClient Cliente(HttpStatusCode estado, string cuerpo) =>
        new(new StubHandler(estado, cuerpo)) { BaseAddress = new Uri("http://area7.test/") };

    [Fact]
    public async Task Http_SinConflicto_DevuelveUnConjuntoVacio()
    {
        var coordinador = UsuarioId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        var adaptador = new ConflictosDelCoordinadorHttp(Cliente(HttpStatusCode.OK, """{"tieneConflicto":false}"""));

        var resultado = await adaptador.Obtener(coordinador, postulante);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.TieneConflictoCon(postulante).Should().BeFalse();
    }

    [Fact]
    public async Task Http_ConConflicto_DevuelveElPostulante()
    {
        var postulante = PostulanteId.Nuevo();
        var adaptador = new ConflictosDelCoordinadorHttp(Cliente(HttpStatusCode.OK, """{"tieneConflicto":true}"""));

        var resultado = await adaptador.Obtener(UsuarioId.Nuevo(), postulante);

        resultado.Valor.TieneConflictoCon(postulante).Should().BeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task Http_ConFalloOFaltaDeRespuesta_NiegaLaDecision(HttpStatusCode estado)
    {
        var adaptador = new ConflictosDelCoordinadorHttp(Cliente(estado, ""));

        var resultado = await adaptador.Obtener(UsuarioId.Nuevo(), PostulanteId.Nuevo());

        resultado.Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task Simulado_SePideExplicitamenteYDevuelveLosConflictosConfigurados()
    {
        var coordinador = UsuarioId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{ConflictosDelCoordinadorSimulado.SeccionConflictos}:0:CoordinadorId"] = coordinador.Valor.ToString(),
                [$"{ConflictosDelCoordinadorSimulado.SeccionConflictos}:0:PostulanteId"] = postulante.Valor.ToString()
            })
            .Build();
        var simulado = ConflictosDelCoordinadorSimulado.Desde(configuracion);

        (await simulado.Obtener(coordinador, postulante)).Valor.TieneConflictoCon(postulante).Should().BeTrue();
        (await simulado.Obtener(UsuarioId.Nuevo(), postulante)).Valor.TieneConflictoCon(postulante).Should().BeFalse();
    }

    [Fact]
    public void SinUrlNiSimulado_ElServicioNoArranca()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Evaluacion"] = _bd.CadenaDeConexion,
                ["Keycloak:UsarDirectorioSimulado"] = "true",
                ["CatalogoDeCiclos:UsarSimulado"] = "true",
                ["CatalogoDePostulaciones:UsarSimulado"] = "true",
                ["ConsultaDeExpediente:UsarSimulada"] = "true",
                ["CondicionesDelPrograma:UsarSimulado"] = "true"
            })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AddLogging();

        var arrancar = () => servicios.AgregarInfraestructura(configuracion);

        arrancar.Should().Throw<InvalidOperationException>().WithMessage($"*{DependencyInjection.ClaveConflictosDelCoordinador}*");
    }

    private sealed class StubHandler(HttpStatusCode estado, string cuerpo) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(estado)
            {
                Content = new StringContent(cuerpo, Encoding.UTF8, "application/json")
            });
    }
}
