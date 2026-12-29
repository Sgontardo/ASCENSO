using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Adapters;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Integration.Tests.Adaptadores;

public class ServicioOtpIdentidadTests
{
    private readonly Guid actor = Guid.NewGuid();
    private const string Operacion = UniversidadAliada.PropositoCambioDeDatosBancarios;
    private static IConfiguration Configuracion() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "https://keycloak.test",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["PROGRAMAS_ADMINISTRACION_CLIENT_ID"] = "programas-prueba",
            ["PROGRAMAS_ADMINISTRACION_CLIENT_SECRET"] = Guid.NewGuid().ToString("N")
        }).Build();

    [Fact]
    public async Task CambioBancario_IdentidadDisponible_UsaElActorYLaMismaHuellaConJwt()
    {
        var fecha = DateTimeOffset.UtcNow;
        var rutas = new List<string>();
        using var http = new HttpClient(new Identidad(async solicitud =>
        {
            var ruta = solicitud.RequestUri!.AbsolutePath;
            rutas.Add(ruta);
            solicitud.Headers.Authorization?.ToString().Should().Be("Bearer prueba");
            var datos = await solicitud.Content!.ReadFromJsonAsync<JsonElement>();
            datos.GetProperty("actorId").GetGuid().Should().Be(actor);
            datos.GetProperty("operacion").GetString().Should().Be(Operacion);
            datos.GetProperty("huella").GetString().Should().Be("huella");
            if (ruta.EndsWith("/emitir"))
            {
                datos.TryGetProperty("codigo", out _).Should().BeFalse();
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { venceEn = fecha.AddMinutes(5) }) };
            }
            datos.GetProperty("codigo").GetString().Should().Be("123456");
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { validadoEn = fecha }) };
        })) { BaseAddress = new Uri("https://administracion.test") };
        var otp = new ServicioOtpIdentidad(http, Configuracion());
        (await otp.EmitirAsync(actor, Operacion, "huella")).Valor.VenceEn.Should().Be(fecha.AddMinutes(5));
        (await otp.ValidarAsync(actor, Operacion, "huella", "123456")).Valor.Should()
            .Be(ComprobanteOtp.Crear(Operacion, "huella", fecha));
        rutas.Should().Equal("/api/identidad/otp/emitir", "/api/identidad/otp/validar");
    }

    [Theory]
    [InlineData(422, "Otp.YaUsado", "Otp.YaUsado")]
    [InlineData(422, "Otp.Incorrecto", "Otp.Incorrecto")]
    [InlineData(429, "", "Otp.DemasiadasSolicitudes")]
    [InlineData(401, "", "Otp.NoDisponible")]
    [InlineData(200, "", "Otp.NoDisponible")]
    public async Task Validar_RespuestaSinComprobante_RechazaElCambio(int estado, string codigo, string esperado)
    {
        using var http = new HttpClient(new Identidad(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)estado)
            { Content = JsonContent.Create(new { codigo }) }))) { BaseAddress = new Uri("https://administracion.test") };
        var otp = new ServicioOtpIdentidad(http, Configuracion());
        (await otp.ValidarAsync(actor, Operacion, "huella", "123456")).Error.Codigo.Should().Be(esperado);
    }

    private sealed class Identidad(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct) =>
            solicitud.RequestUri!.Host == "keycloak.test"
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "prueba" }) })
                : responder(solicitud);
    }
}
