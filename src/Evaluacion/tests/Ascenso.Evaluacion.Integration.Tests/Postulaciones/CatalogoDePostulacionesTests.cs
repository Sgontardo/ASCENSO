using System.Net;
using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Postulaciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Postulaciones;

/// <summary>
/// Capa anticorrupción hacia las postulaciones del Área 1 (HU-16, RD-48): el adaptador HTTP traduce la respuesta y
/// descarta lo que no es del ciclo; el simulado lee la configuración; sin ninguno, el servicio no arranca (D-A2-08).
/// </summary>
public class CatalogoDePostulacionesTests
{
    private static readonly Guid Ciclo = Guid.NewGuid();
    private static readonly Guid OtroCiclo = Guid.NewGuid();
    private static readonly Guid Programa = Guid.NewGuid();
    private static readonly Guid Postulacion = Guid.NewGuid();
    private static readonly Guid Postulante = Guid.NewGuid();
    private static readonly Guid Universidad = Guid.NewGuid();
    private static readonly Guid Carrera = Guid.NewGuid();

    /// <summary>Servidor del Área 1 simulado: devuelve una postulación del ciclo y una de otro ciclo.</summary>
    private sealed class Area1Simulada : HttpMessageHandler
    {
        public List<Uri> Solicitudes { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            Solicitudes.Add(solicitud.RequestUri!);
            var json = $$"""
                [
                  {"id":"{{Postulacion}}","postulanteId":"{{Postulante}}","cicloId":"{{Ciclo}}","programaId":"{{Programa}}",
                   "nombreDelPostulante":"María Rodríguez","recibidaEn":"2026-11-12T05:00:00-04:00","estado":"EnEvaluacion",
                   "universidad":"UCAB","carrera":"Ingeniería Informática"},
                  {"id":"{{Guid.NewGuid()}}","postulanteId":"{{Guid.NewGuid()}}","cicloId":"{{OtroCiclo}}","programaId":"{{Programa}}",
                   "nombreDelPostulante":"De otro ciclo","recibidaEn":"2026-11-12T09:00:00Z"}
                ]
                """;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }

    [Fact]
    public async Task Http_TraduceLasPostulaciones_YDescartaLasDeOtroCiclo()
    {
        var servidor = new Area1Simulada();
        var catalogo = new CatalogoDePostulacionesHttp(
            new HttpClient(servidor) { BaseAddress = new Uri("http://area1.local/api/postulaciones/") });

        var postulaciones = await catalogo.ObtenerEnEvaluacion(new CicloId(Ciclo));

        postulaciones.Should().ContainSingle().Which.Should().Be(new PostulacionEnEvaluacion(
            new PostulacionId(Postulacion), new PostulanteId(Postulante), new CicloId(Ciclo), new ProgramaId(Programa),
            "María Rodríguez", new DateTimeOffset(2026, 11, 12, 9, 0, 0, TimeSpan.Zero),
            "UCAB", "Ingeniería Informática", "María Rodríguez"));
        postulaciones[0].RecibidaEn.Offset.Should().Be(TimeSpan.Zero);
        servidor.Solicitudes.Should().ContainSingle().Which.PathAndQuery
            .Should().Be($"/api/postulaciones/ciclos/{Ciclo}/postulaciones?estado=EnEvaluacion");
    }

    [Fact]
    public async Task Http_LosIdentificadoresAcademicosOpcionales_LleganCuandoElArea1LosDevuelve()
    {
        var json = $$"""
            {"id":"{{Postulacion}}","postulanteId":"{{Postulante}}","cicloId":"{{Ciclo}}","programaId":"{{Programa}}",
             "nombreDelPostulante":"María Rodríguez","recibidaEn":"2026-11-12T09:00:00Z",
             "identificacion":"V-12345678","universidadId":"{{Universidad}}","carreraId":"{{Carrera}}"}
            """;
        var servidor = new ServidorDeUnaPostulacion(json);
        var catalogo = new CatalogoDePostulacionesHttp(
            new HttpClient(servidor) { BaseAddress = new Uri("http://area1.local/api/postulaciones/") });

        var postulacion = (await catalogo.ObtenerEnEvaluacion(new CicloId(Ciclo))).Should().ContainSingle().Subject;

        postulacion.Identificacion.Should().Be("V-12345678");
        postulacion.UniversidadId.Should().Be(Universidad);
        postulacion.CarreraId.Should().Be(Carrera);
    }

    [Fact]
    public async Task Http_SinIdentificacion_UsaElNombreDelPostulanteComoRespaldo()
    {
        var json = $$"""
            {"id":"{{Postulacion}}","postulanteId":"{{Postulante}}","cicloId":"{{Ciclo}}","programaId":"{{Programa}}",
             "nombreDelPostulante":"V-12345678","recibidaEn":"2026-11-12T09:00:00Z"}
            """;
        var servidor = new ServidorDeUnaPostulacion(json);
        var catalogo = new CatalogoDePostulacionesHttp(
            new HttpClient(servidor) { BaseAddress = new Uri("http://area1.local/api/postulaciones/") });

        var postulacion = (await catalogo.ObtenerEnEvaluacion(new CicloId(Ciclo))).Should().ContainSingle().Subject;

        postulacion.Identificacion.Should().Be("V-12345678");
        postulacion.UniversidadId.Should().BeNull();
        postulacion.CarreraId.Should().BeNull();
    }

    private sealed class ServidorDeUnaPostulacion(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"[{json}]", Encoding.UTF8, "application/json")
            });
    }

    [Fact]
    public async Task Simulado_LeeLasPostulacionesDeLaConfiguracion_YFiltraPorCiclo()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:Id"] = Postulacion.ToString(),
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:PostulanteId"] = Postulante.ToString(),
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:CicloId"] = Ciclo.ToString(),
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:ProgramaId"] = Programa.ToString(),
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:NombreDelPostulante"] = "María Rodríguez",
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:RecibidaEn"] = "2026-11-12T09:00:00Z",
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:Universidad"] = "UCAB",
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:Carrera"] = "Ingeniería Informática",
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:Identificacion"] = "V-12345678",
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:UniversidadId"] = Universidad.ToString(),
            ["CatalogoDePostulacionesSimulado:Postulaciones:0:CarreraId"] = Carrera.ToString()
        }).Build();
        var catalogo = CatalogoDePostulacionesSimulado.Desde(configuracion);

        (await catalogo.ObtenerEnEvaluacion(new CicloId(Ciclo))).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { NombreDelPostulante = "María Rodríguez", Universidad = "UCAB",
                Carrera = "Ingeniería Informática", Identificacion = "V-12345678", UniversidadId = (Guid?)Universidad,
                CarreraId = (Guid?)Carrera });
        (await catalogo.ObtenerEnEvaluacion(new CicloId(OtroCiclo))).Should().BeEmpty();
    }

    [Fact]
    public void SinUrlNiSimulado_ElServicioNoArranca()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Evaluacion"] = "Host=localhost;Database=x;Username=x;Password=x",
            ["Keycloak:UsarDirectorioSimulado"] = "true",
            ["CatalogoDeCiclos:UsarSimulado"] = "true",
            ["ConsultaDeExpediente:UsarSimulada"] = "true", ["ConflictosDelCoordinador:UsarSimulado"] = "true"
        }).Build();

        var registrar = () => new ServiceCollection().AgregarInfraestructura(configuracion);

        registrar.Should().Throw<InvalidOperationException>().WithMessage("*AREA1_POSTULACIONES_URL*");
    }

    [Fact]
    public void ConUrl_RegistraElAdaptadorHttp()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Evaluacion"] = "Host=localhost;Database=x;Username=x;Password=x",
            ["Keycloak:UsarDirectorioSimulado"] = "true",
            ["CatalogoDeCiclos:UsarSimulado"] = "true",
            ["ConsultaDeExpediente:UsarSimulada"] = "true", ["ConflictosDelCoordinador:UsarSimulado"] = "true",
            ["CondicionesDelPrograma:UsarSimulado"] = "true",
            [DependencyInjection.ClaveCatalogoDePostulaciones] = "http://area1.local/api/postulaciones"
        }).Build();

        using var servicios = new ServiceCollection().AddLogging().AgregarInfraestructura(configuracion)
            .BuildServiceProvider();

        servicios.GetRequiredService<ICatalogoDePostulaciones>().Should().BeOfType<CatalogoDePostulacionesHttp>();
    }
}
