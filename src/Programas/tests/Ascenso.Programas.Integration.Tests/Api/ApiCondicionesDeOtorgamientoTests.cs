using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ApiCondicionesDeOtorgamientoTests(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    [Fact]
    public async Task DevuelveElCupoLimitadoPorElProgramaYElMontoDelPeriodoSinReservar()
    {
        var periodo = Guid.NewGuid();
        var universidad = await api.RegistrarUniversidadAsync(datosDeCarreras:
            [new { Nombre = "Ingeniería Informática", PeriodoAcademicoId = periodo, Costo = 1_200m }]);
        var programa = await api.RegistrarProgramaVigenteAsync(cupo: 3, universidadElegible: universidad,
            cobertura: new { Tipo = 2, Porcentaje = 50 });
        var ciclo = Guid.NewGuid();
        var postulacion = Guid.NewGuid();
        var ruta = $"/api/programas/{programa.Id}/ciclos/{ciclo}/condiciones-de-otorgamiento";
        var solicitud = new { postulacionIds = new[] { postulacion } };
        using var integracion = api.Cliente("Integracion", con2FA: false);
        var reserva = await integracion.PostAsJsonAsync($"/api/programas/{programa.Id}/reservas", new
        {
            Origen = "Oferta", OrigenId = Guid.NewGuid(), PeriodoAcademicoId = periodo,
            Monto = 1_000m, OperacionId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.Created, reserva.StatusCode);

        using var proveedor = api.WithWebHostBuilder(builder => builder
            .UseSetting("AREA1_CICLOS_URL", "https://postulaciones.prueba")
            .UseSetting("AREA1_POSTULACIONES_URL", "https://postulaciones.prueba")
            .UseSetting("PROGRAMAS_POSTULACIONES_CLIENT_ID", "programas-prueba")
            .UseSetting("PROGRAMAS_POSTULACIONES_CLIENT_SECRET", "valor-de-prueba")
            .ConfigureTestServices(services => services.AddHttpClient("CondicionesDeOtorgamiento")
                .ConfigurePrimaryHttpMessageHandler(() => new PostulacionesDePrueba(programa.Id, ciclo, periodo,
                    postulacion, universidad.Id, universidad.Carreras["Ingeniería Informática"]))));
        using var cliente = proveedor.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.PostAsJsonAsync(ruta, solicitud)).StatusCode);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("Direccion"));
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsJsonAsync(ruta, solicitud)).StatusCode);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("Integracion", con2FA: false));

        for (var intento = 0; intento < 2; intento++)
        {
            using var respuesta = await cliente.PostAsJsonAsync(ruta, solicitud);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var resultado = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, resultado.GetProperty("cupoDelCiclo").GetInt32());
            Assert.Equal(4_000m, resultado.GetProperty("presupuestoDisponible").GetDecimal());
            var monto = Assert.Single(resultado.GetProperty("montosEstimados").EnumerateArray());
            Assert.Equal(postulacion, monto.GetProperty("postulacionId").GetGuid());
            Assert.Equal(600m, monto.GetProperty("montoEstimado").GetDecimal());
        }

        Assert.Equal(HttpStatusCode.BadRequest,
            (await cliente.PostAsJsonAsync(ruta, new { postulacionIds = new[] { Guid.Empty } })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await cliente.PostAsJsonAsync(ruta, new { postulacionIds = new[] { Guid.NewGuid() } })).StatusCode);
    }

    private sealed class PostulacionesDePrueba(Guid programa, Guid ciclo, Guid periodo, Guid postulacion,
        Guid universidad, Guid carrera) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post && ruta == "/realms/ascenso/protocol/openid-connect/token")
                return Responder(new { access_token = "token-para-postulaciones" });

            Assert.Equal("token-para-postulaciones", request.Headers.Authorization?.Parameter);
            Assert.Equal(HttpMethod.Get, request.Method);
            if (ruta == $"/ciclos/{ciclo}")
                return Responder(new { id = ciclo, programaId = programa, periodoAcademicoId = periodo, cupo = 3 });

            Assert.Equal($"/ciclos/{ciclo}/postulaciones", ruta);
            Assert.Equal("?estado=EnEvaluacion", request.RequestUri.Query);
            return Responder(new[]
            {
                new { id = postulacion, cicloId = ciclo, programaId = programa, universidadId = universidad, carreraId = carrera }
            });
        }

        private static Task<HttpResponseMessage> Responder<T>(T datos) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(datos) });
    }
}
