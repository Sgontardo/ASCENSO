using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;
using Ascenso.GestionDeBecas.Domain.Comun;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public partial class GestionDeBecasApiTests
{
    [Fact]
    public async Task Hu55_solo_validaciones_otp_consumen_el_limite_compartido()
    {
        var intentos = 0;
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            PermitirCaso(s, "otp");
            s.AddHttpClient<IServicioOtp, Infrastructure.Seguridad.ServicioOtpIdentidad>(c => c.BaseAddress = new Uri("http://identidad/"))
                .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(req =>
                {
                    intentos++;
                    return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.UnprocessableEntity)
                    { Content = JsonContent.Create(new { codigo = "Otp.Incorrecto", intentosRestantes = 1 }) });
                }));
        }));
        using var cliente = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var id = await ConsecuenciasTests.Preparar(db, "Activa", C.Revocacion);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Coordinador", sujeto: Guid.NewGuid(), otp: true));
        var url = $"/api/seguimiento/becas/consecuencias/{id}/";
        for (var i = 0; i < 10; i++)
        {
            var rechazo = await cliente.PostAsJsonAsync(url + "confirmar", new { justificacion = "Caso grave", codigo = "123456" });
            Assert.Equal(422, (int)rechazo.StatusCode);
        }
        var limite = await cliente.PostAsJsonAsync($"/api/seguimiento/becas/{id}/revocar",
            new { causa = "Otra", motivo = "Caso grave", codigoOtp = "123456" });
        Assert.Equal(429, (int)limite.StatusCode);
        Assert.NotNull(limite.Headers.RetryAfter);
        Assert.Equal(10, intentos);
        var ajuste = await cliente.PostAsJsonAsync(url + "ajustar", new { justificacion = "Revisión", nuevaConsecuencia = "Suspension" });
        Assert.Equal(200, (int)ajuste.StatusCode);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task OtpDeConsecuenciaApi_AlConfirmarRevocacionHu55_RevocaBeca(bool ajustar, bool invalido)
    {
        string? emitida = null;
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            PermitirCaso(s, "otp");
            s.AddHttpClient<IServicioOtp, Infrastructure.Seguridad.ServicioOtpIdentidad>(c => c.BaseAddress = new Uri("http://identidad/"))
                .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(async req =>
                {
                    var datos = await req.Content!.ReadFromJsonAsync<System.Text.Json.JsonElement>();
                    var huella = datos.GetProperty("huella").GetString();
                    if (req.RequestUri!.AbsolutePath.EndsWith("/emitir"))
                    {
                        emitida = huella;
                        return new() { Content = JsonContent.Create(new { venceEn = DateTimeOffset.UtcNow.AddMinutes(5) }) };
                    }
                    Assert.Equal(emitida, huella);
                    return invalido ? new(System.Net.HttpStatusCode.UnprocessableEntity) { Content = JsonContent.Create(new { codigo = "Otp.Incorrecto", intentosRestantes = 1 }) }
                        : new() { Content = JsonContent.Create(new { validadoEn = DateTimeOffset.UtcNow }) };
                }));
        }));
        using var cliente = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var id = await ConsecuenciasTests.Preparar(db, ajustar ? "Suspendida" : "Activa", ajustar ? C.Suspension : C.Revocacion);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Coordinador", sujeto: Guid.NewGuid(), otp: true));
        var url = $"/api/seguimiento/becas/consecuencias/{id}/";
        var datos = new { justificacion = "Caso grave", nuevaConsecuencia = ajustar ? "Revocacion" : null };
        Assert.Equal(200, (int)(await cliente.PostAsJsonAsync(url + "otp", datos)).StatusCode);
        Assert.NotNull(emitida);
        var r = await cliente.PostAsJsonAsync(url + (ajustar ? "ajustar" : "confirmar"), new { datos.justificacion, datos.nuevaConsecuencia, codigo = "123456" });
        Assert.Equal(invalido ? 422 : 200, (int)r.StatusCode);
        Assert.Equal(invalido ? "Activa" : "Revocada", (await db.Becas.SingleAsync()).Estado);
        Assert.Equal(invalido ? "Pendiente" : ajustar ? "Ajustada" : "Confirmada", (await db.Set<ConsecuenciaPropuesta>().SingleAsync()).Estado);
        if (!invalido)
        {
            Assert.Null((await db.Becas.SingleAsync()).SuspensionId);
            var pagos = await scope.ServiceProvider.GetRequiredService<IBecasQueries>().ObtenerEstadoParaPagosAsync(new(id));
            Assert.Equal("Revocada", pagos!.Estado);
            var mensaje = await db.OutboxMensajes.SingleAsync(x => x.Tipo == "BecaRevocada");
            var contenido = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(mensaje.Contenido);
            Assert.Equal("IncumplimientoGrave", contenido.GetProperty("causa").GetString());
            Assert.Equal(2, contenido.GetProperty("versionFinancieraAnterior").GetInt64());
            Assert.Equal(3, contenido.GetProperty("versionDeEstado").GetInt64());
        }
    }
}
