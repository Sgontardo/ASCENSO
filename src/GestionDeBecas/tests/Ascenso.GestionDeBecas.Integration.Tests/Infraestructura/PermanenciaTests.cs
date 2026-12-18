using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;
namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;
[Collection(ColeccionPostgres.Nombre)]
public class PermanenciaTests(PostgresFixture postgres)
{
    sealed class Simulado : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method == HttpMethod.Post) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "prueba" }) });
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Contains("configuracion-academica", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { escalaMinima = 0, escalaMaxima = 10, coordinadorId = Guid.NewGuid(), condiciones = new[] { new { nombre = "Horas", tipoDeDato = 1, obligatoria = true, minimo=40, consecuencia="Suspension", campoAcademico="Valores" } } }) });
        }
    }
    [Fact]
    public async Task Consulta_con_token_de_servicio()
    {
        var c = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AREA3_PROGRAMAS_URL"] = "https://programas",
            ["KEYCLOAK_URL"] = "https://id",
            ["KEYCLOAK_REALM"] = "test",
            ["GESTION_BECAS_CONFIGURACION_ACADEMICA_CLIENT_ID"] = "test",
            ["GESTION_BECAS_CONFIGURACION_ACADEMICA_CLIENT_SECRET"] = "test"
        }).Build();
        using var http = new HttpClient(new Simulado());
        var r = await new ConfiguracionAcademicaHttp(http, c).Obtener(Guid.NewGuid(), Guid.NewGuid(), default);
        Assert.Equal("Suspension",r.Valor.Condiciones[0].Consecuencia?.ToString());
        Assert.Equal(10, r.Valor.EscalaMaxima);
        Assert.Equal("Horas", Assert.Single(r.Valor.Condiciones).Nombre);
    }
    [Theory]
    [InlineData("null")]
    [InlineData("123")]
    [InlineData("\"Otra\"")]
    public void Admite_campos_desconocidos(string valor)
    {
        using var json = System.Text.Json.JsonDocument.Parse("{\"condiciones\":[{\"nombre\":\"A\",\"consecuencia\":"+valor+",\"campoAcademico\":"+valor+"}]}");
        Assert.Null(ConfiguracionAcademicaHttp.Leer(json.RootElement)!.Condiciones.Single().Consecuencia);
    }

    sealed class Destino : HttpMessageHandler
    {
        public List<string> Historial { get; } = [];
        public int Intentos;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var host = request.RequestUri!.Host;
            if (host == "id") return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "test" }) };
            var cuerpo = await request.Content!.ReadAsStringAsync(ct);
            Historial.Add(cuerpo);
            if (host == "comunicaciones")
            {
                Assert.DoesNotContain("obtenido", cuerpo);
                if (++Intentos == 1) return new(HttpStatusCode.ServiceUnavailable);
            }
            return new(HttpStatusCode.OK);
        }
    }
    [Fact]
    public async Task Aviso_permanencia_reintenta_sin_exponer_nota()
    {
        var destino = new Destino();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => destino),
            new Dictionary<string, string?> { ["GESTION_BECAS_COMUNICACIONES_EVENTOS_URL"] = "https://comunicaciones/internos/eventos" });
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = Guid.NewGuid(),
            Tipo = "PermanenciaIncumplida",
            Origen = "Ascenso.GestionDeBecas",
            Contenido = "{\"condicionesIncumplidas\":[{\"obtenido\":19}]}",
            CreadoEn = DateTimeOffset.UtcNow,
            OcurridoEn = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        var d = scope.ServiceProvider.GetRequiredService<Infrastructure.Mensajeria.DespachadorDeOutbox>();
        Assert.Equal(0, await d.DespacharPendientesAsync());
        Assert.Equal(1, await d.DespacharPendientesAsync());
        Assert.Equal(2, destino.Intentos);
        Assert.Single(destino.Historial.Distinct());
        Assert.Equal(0, await d.DespacharPendientesAsync());
    }

}
