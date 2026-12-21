using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Microsoft.Extensions.Configuration;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

public class LineaDeTiempoHttpTests
{
    sealed class Servidor(Func<HttpRequestMessage,HttpResponseMessage> respuesta) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(r.RequestUri!.Host == "identidad"
                ? new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "prueba" }) } : respuesta(r));
    }

    [Theory]
    [InlineData("completa")]
    [InlineData("incompleta")]
    [InlineData("redirige")]
    [InlineData("otra")]
    [InlineData("timeout")]
    [InlineData("invalida")]
    public async Task D8_no_expone_datos_externos_y_degrada(string caso)
    {
        var id = Guid.NewGuid();
        var evento = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["KEYCLOAK_URL"]="https://identidad", ["KEYCLOAK_REALM"]="test",
            ["GESTION_BECAS_D8_CLIENT_ID"]="test", ["GESTION_BECAS_D8_CLIENT_SECRET"]="test",
            ["GESTION_BECAS_D8_URL"]="https://reporteria"
        }).Build();
        using var cliente = new HttpClient(new Servidor(r =>
        {
            Assert.Equal($"/internos/becas/{id}/linea-de-tiempo",r.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", r.Headers.Authorization?.Scheme);
            if (caso == "timeout") throw new TaskCanceledException();
            if (caso == "redirige") return new(HttpStatusCode.Redirect);
            if (caso == "invalida") return new(HttpStatusCode.OK) { Content = new StringContent("{") };
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                becaId = caso == "otra" ? Guid.NewGuid() : id, completa = caso == "completa",
                registros = new[] { new { registroId = evento, accion = "DesembolsoPagado", ocurridoEn = DateTimeOffset.UtcNow,
                    justificacion = "12345678901234567890", datos = new { cuenta = "12345678901234567890" } } }
            }) };
        }));
        var fuente = await new ReporteriaDeBecasHttp(cliente,config).Leer(id,default);
        Assert.Equal(caso != "completa", fuente.Parcial);
        if (caso == "completa") Assert.Equal(evento, Assert.Single(fuente.Hitos).EventoId);
        if (caso == "otra") Assert.Empty(fuente.Hitos);
        Assert.DoesNotContain("12345678901234567890", JsonSerializer.Serialize(fuente));
    }

    [Theory]
    [InlineData("ok", true, null)]
    [InlineData("403", false, "General.AccesoDenegado")]
    [InlineData("redirige", false, "Transitorio.Autorizacion")]
    [InlineData("timeout", false, "Transitorio.Autorizacion")]
    public async Task Contexto_de_personal_maneja_respuestas_y_errores(string caso, bool exito, string? codigo)
    {
        var usuario = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AREA7_AUTORIZACION_URL"] = "https://administracion"
        }).Build();
        using var cliente = new HttpClient(new Servidor(r =>
        {
            Assert.Equal($"/internos/autorizacion/contexto/{usuario}", r.RequestUri!.AbsolutePath);
            if (caso == "timeout") throw new TaskCanceledException();
            if (caso == "403") return new(HttpStatusCode.Forbidden);
            if (caso == "redirige") return new(HttpStatusCode.Redirect);
            return new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new ContextoPersonal(
                    usuario, "Interno", true, "AdministradorFinanciero", "Todos", [], [], []))
            };
        }));
        var r = await new ContextoDePersonalHttp(cliente, config).Obtener(usuario, "AdministradorFinanciero", default);
        Assert.Equal(exito, r.EsExito);
        if (!exito) Assert.Equal(codigo, r.Error.Codigo);
    }
}
