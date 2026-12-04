using System.Net;
using System.Text;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;

namespace Ascenso.Desembolsos.Integration.Tests.Seguimiento;

internal sealed class ManejadorHttpFalso : HttpMessageHandler
{
    public HttpRequestMessage? Peticion { get; private set; }
    public HttpStatusCode Estado { get; set; } = HttpStatusCode.OK;
    public string Cuerpo { get; set; } = "{}";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Peticion = request;
        return Task.FromResult(new HttpResponseMessage(Estado)
        {
            Content = new StringContent(Cuerpo, Encoding.UTF8, "application/json")
        });
    }
}

public class ConsultaEstadoBecaSeguimientoTests
{
    private readonly ManejadorHttpFalso _http = new();
    private readonly BecaId _becaId = BecaId.Nuevo();
    private readonly BecarioId _becarioId = BecarioId.Nuevo();

    private ConsultaEstadoBecaSeguimiento Crear() =>
        new(new HttpClient(_http) { BaseAddress = new Uri("http://seguimiento.test/gw/") });

    private string Cuerpo(string estado) => $"{{\"becarioId\":\"{_becarioId.Valor}\",\"estado\":\"{estado}\"}}";

    [Fact]
    public async Task Consulta_la_ruta_acordada_y_devuelve_la_informacion_de_la_beca()
    {
        _http.Cuerpo = Cuerpo("Activa");

        var r = await Crear().ObtenerAsync(_becaId, CancellationToken.None);

        _http.Peticion!.Method.Should().Be(HttpMethod.Get);
        _http.Peticion.RequestUri!.ToString().Should().Be(
            $"http://seguimiento.test/gw/api/seguimiento/becas/{_becaId.Valor}/estado-para-pagos");
        r.Should().Be(new InformacionDeBeca(_becarioId, EstadoDeLaBeca.Activa));
    }

    [Theory]
    [InlineData("Otorgada", EstadoDeLaBeca.Otorgada)]
    [InlineData("activa", EstadoDeLaBeca.Activa)]
    [InlineData("Renovada", EstadoDeLaBeca.Renovada)]
    [InlineData("Suspendida", EstadoDeLaBeca.Suspendida)]
    [InlineData("Concluida", EstadoDeLaBeca.Concluida)]
    [InlineData("REVOCADA", EstadoDeLaBeca.Revocada)]
    public async Task Traduce_el_estado_de_Seguimiento_al_enum(string texto, EstadoDeLaBeca esperado)
    {
        _http.Cuerpo = Cuerpo(texto);

        var r = await Crear().ObtenerAsync(_becaId, CancellationToken.None);

        r!.Estado.Should().Be(esperado);
    }

    [Fact]
    public async Task Beca_inexistente_404_devuelve_null()
    {
        _http.Estado = HttpStatusCode.NotFound;

        (await Crear().ObtenerAsync(_becaId, CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Error_del_servicio_lanza_en_lugar_de_devolver_null()
    {
        _http.Estado = HttpStatusCode.ServiceUnavailable;

        var accion = () => Crear().ObtenerAsync(_becaId, CancellationToken.None);

        await accion.Should().ThrowAsync<HttpRequestException>();
    }

    [Theory]
    [InlineData("Inventada")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData("Habilitada")]
    public async Task Estado_desconocido_falla_cerrado(string estado)
    {
        _http.Cuerpo = Cuerpo(estado);

        var accion = () => Crear().ObtenerAsync(_becaId, CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Respuesta_sin_becarioId_falla_cerrado()
    {
        _http.Cuerpo = "{\"estado\":\"Activa\"}";

        var accion = () => Crear().ObtenerAsync(_becaId, CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
    }
}
