using System.Net;
using System.Net.Http.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

public sealed class ConveniosHttpTests
{
    [Theory]
    [InlineData("https://programas.example")]
    [InlineData("https://programas.example/api")]
    [InlineData("https://programas.example/api/programas/")]
    public async Task ConsultarConvenios_CatalogosReales_UsaContratoYToken(string urlProgramas)
    {
        var universidadId = Guid.NewGuid();
        var carreraId = Guid.NewGuid();
        var pedidosDeToken = 0;
        var rutas = new List<string>();
        await using var servicios = CrearServicios(
            urlProgramas,
            async (solicitud, ct) =>
            {
                pedidosDeToken++;
                solicitud.Method.Should().Be(HttpMethod.Post);
                solicitud.RequestUri!.AbsoluteUri.Should().Be(
                    "https://identidad.example/realms/ascenso/protocol/openid-connect/token");
                var datos = await solicitud.Content!.ReadAsStringAsync(ct);
                datos.Should().Contain("grant_type=client_credentials")
                    .And.Contain("client_id=postulaciones")
                    .And.Contain("client_secret=secreto-de-prueba");
                return Ok(new { access_token = "token-de-servicio", expires_in = 300 });
            },
            (solicitud, _) =>
            {
                (solicitud.Headers.Authorization?.ToString()).Should().Be("Bearer token-de-servicio");
                var ruta = solicitud.RequestUri!.AbsolutePath;
                rutas.Add(ruta);
                return Task.FromResult(ruta.EndsWith("/carreras", StringComparison.Ordinal)
                    ? Ok(new[] { new CarreraElegibleDto(carreraId, "Informática") })
                    : Ok(new[] { new UniversidadConvenioDto(universidadId, "Universidad", "Vigente") }));
            });
        var convenios = servicios.GetRequiredService<IConvenios>();

        (await convenios.UniversidadesConConvenioVigenteAsync()).Should().ContainSingle(u => u.Id == universidadId);
        (await convenios.CarrerasElegiblesAsync(universidadId)).Should().ContainSingle(c => c.Id == carreraId);
        rutas.Should().Equal("/api/programas/convenios/universidades-vigentes",
            $"/api/programas/convenios/universidades/{universidadId}/carreras");
        pedidosDeToken.Should().Be(1);
    }

    [Fact]
    public async Task ConsultarConvenios_CredencialesRechazadas_NoConsultaProgramas()
    {
        await using var servicios = CrearServicios(
            "https://programas.example/api/programas",
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)),
            (_, _) => throw new InvalidOperationException("Programas no debe recibir la solicitud."));
        var consulta = new ListarUniversidadesQueryHandler(servicios.GetRequiredService<IConvenios>());

        var resultado = await consulta.Handle(new ListarUniversidadesQuery(), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Area3.NoDisponible");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "Universidad.NoEncontrada")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "Area3.NoDisponible")]
    public async Task ConsultarConvenios_UniversidadAusenteOCaida_DistingueErrores(HttpStatusCode estado, string codigo)
    {
        await using var servicios = CrearServicios(
            "https://programas.example/api/programas",
            (_, _) => Task.FromResult(Ok(new { access_token = "token-de-servicio", expires_in = 300 })),
            (_, _) => Task.FromResult(new HttpResponseMessage(estado)));
        var consulta = new ListarCarrerasQueryHandler(servicios.GetRequiredService<IConvenios>());

        var resultado = await consulta.Handle(new ListarCarrerasQuery(Guid.NewGuid()), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(codigo);
    }

    private static ServiceProvider CrearServicios(
        string urlProgramas,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> keycloak,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> programas)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postulaciones"] = "Host=localhost;Database=pruebas",
            ["AREA3_PROGRAMAS_URL"] = urlProgramas,
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.example/realms/ascenso",
            ["POSTULACIONES_CONVENIOS_CLIENT_ID"] = "postulaciones",
            ["POSTULACIONES_CONVENIOS_CLIENT_SECRET"] = "secreto-de-prueba"
        }).Build();

        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(configuracion);
        servicios.AddHttpClient("KeycloakConvenios").ConfigurePrimaryHttpMessageHandler(() => new RespuestaHttp(keycloak));
        servicios.AddHttpClient(nameof(IConvenios)).ConfigurePrimaryHttpMessageHandler(() => new RespuestaHttp(programas));
        return servicios.BuildServiceProvider();
    }

    private static HttpResponseMessage Ok<T>(T contenido) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(contenido) };

    private sealed class RespuestaHttp(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> enviar) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage solicitud, CancellationToken cancellationToken) => enviar(solicitud, cancellationToken);
    }
}
