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
/// Capa anticorrupción hacia el expediente del Área 1 (HU-17): el adaptador HTTP traduce la respuesta y el 404,
/// el simulado lee la configuración, y sin ninguno de los dos el servicio no arranca (D-A2-08).
/// </summary>
public class ConsultaDeExpedienteTests
{
    private static readonly Guid Postulacion = Guid.NewGuid();

    /// <summary>Servidor del Área 1 simulado: conoce el expediente de una sola postulación.</summary>
    private sealed class Area1Simulada : HttpMessageHandler
    {
        public List<Uri> Solicitudes { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            Solicitudes.Add(solicitud.RequestUri!);
            if (solicitud.RequestUri!.AbsolutePath != $"/api/postulaciones/postulaciones/{Postulacion}/expediente")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            const string json = """
                {"postulacionId":"ignorado","datos":[{"nombre":"Promedio","valor":"18,5"},{"nombre":"Ingreso familiar","valor":"Bajo"}],
                 "documentos":[{"nombre":"Constancia de notas","tipo":"pdf","enlace":"https://almacenamiento/notas.pdf"}],
                 "ingresoFamiliarExacto":1234}
                """;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }

    private static (ConsultaDeExpedienteHttp Consulta, Area1Simulada Servidor) Http()
    {
        var servidor = new Area1Simulada();
        return (new ConsultaDeExpedienteHttp(
            new HttpClient(servidor) { BaseAddress = new Uri("http://area1.local/api/postulaciones/") }), servidor);
    }

    [Fact]
    public async Task Http_TraduceLosDatosYLosDocumentos_SoloConLoQueNecesitaEvaluacion()
    {
        var (consulta, servidor) = Http();

        var expediente = await consulta.Obtener(new PostulacionId(Postulacion));

        expediente!.PostulacionId.Should().Be(new PostulacionId(Postulacion));
        expediente.Datos.Should().Equal(
            new DatoDelExpediente("Promedio", "18,5"), new DatoDelExpediente("Ingreso familiar", "Bajo"));
        expediente.Documentos.Should().Equal(
            new DocumentoDelExpediente("Constancia de notas", "pdf", "https://almacenamiento/notas.pdf"));
        servidor.Solicitudes.Should().ContainSingle();
    }

    [Fact]
    public async Task Http_UnaPostulacionSinExpediente_DevuelveNull() =>
        (await Http().Consulta.Obtener(PostulacionId.Nuevo())).Should().BeNull();

    [Fact]
    public async Task Simulada_LeeLosExpedientesDeLaConfiguracion_YDaUnoGenericoParaLasDemas()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConsultaDeExpedienteSimulada:Expedientes:0:PostulacionId"] = Postulacion.ToString(),
            ["ConsultaDeExpedienteSimulada:Expedientes:0:Datos:0:Nombre"] = "Promedio",
            ["ConsultaDeExpedienteSimulada:Expedientes:0:Datos:0:Valor"] = "18,5",
            ["ConsultaDeExpedienteSimulada:Expedientes:0:Documentos:0:Nombre"] = "Ensayo",
            ["ConsultaDeExpedienteSimulada:Expedientes:0:Documentos:0:Tipo"] = "pdf",
            ["ConsultaDeExpedienteSimulada:Expedientes:0:Documentos:0:Enlace"] = "https://almacenamiento/ensayo.pdf"
        }).Build();
        var consulta = ConsultaDeExpedienteSimulada.Desde(configuracion);

        var configurado = await consulta.Obtener(new PostulacionId(Postulacion));
        var generico = await consulta.Obtener(PostulacionId.Nuevo());

        configurado!.Datos.Should().Equal(new DatoDelExpediente("Promedio", "18,5"));
        configurado.Documentos.Single().Enlace.Should().Be("https://almacenamiento/ensayo.pdf");
        generico!.Documentos.Should().NotBeEmpty();
    }

    private static IConfiguration Configuracion(params (string Clave, string Valor)[] valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Evaluacion"] = "Host=localhost;Database=evaluacion",
                ["Keycloak:UsarDirectorioSimulado"] = "true",
                ["CatalogoDeCiclos:UsarSimulado"] = "true",
                ["CatalogoDePostulaciones:UsarSimulado"] = "true",
                ["CondicionesDelPrograma:UsarSimulado"] = "true", ["ConflictosDelCoordinador:UsarSimulado"] = "true"
            }.Concat(valores.Select(v => new KeyValuePair<string, string?>(v.Clave, v.Valor)))).Build();

    [Fact]
    public void SinUrlNiSimulada_ElServicioNoArranca()
    {
        var registrar = () => new ServiceCollection().AgregarInfraestructura(Configuracion());

        registrar.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{DependencyInjection.ClaveConsultaDeExpediente}*");
    }

    [Fact]
    public void ConUrl_SeRegistraElAdaptadorHttp()
    {
        using var servicios = new ServiceCollection().AddLogging()
            .AgregarInfraestructura(Configuracion((DependencyInjection.ClaveConsultaDeExpediente, "http://area1.local/api")))
            .BuildServiceProvider();

        servicios.GetRequiredService<IConsultaDeExpediente>().Should().BeOfType<ConsultaDeExpedienteHttp>();
    }
}
