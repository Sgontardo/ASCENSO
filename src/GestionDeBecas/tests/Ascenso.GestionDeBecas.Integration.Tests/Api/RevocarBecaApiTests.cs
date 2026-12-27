using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Infrastructure.Autorizacion;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public partial class GestionDeBecasApiTests
{
    [Theory]
    [InlineData("otorgada", 200)]
    [InlineData("activa", 200)]
    [InlineData("concurrente", 200)]
    [InlineData("sinToken", 401)]
    [InlineData("servicioCaido", 503)]
    [InlineData("sinCorreo", 422)]
    [InlineData("sinOtp", 403)]
    [InlineData("conflicto", 403)]
    [InlineData("invalido", 422)]
    [InlineData("fallaBitacora", 500)]
    [InlineData("limite", 429)]
    public async Task RevocarBeca_ConOtpValido_RevocaCorrectamente(string caso, int esperado)
    {
        string? huella = null;
        var persona = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var consultas = 0;
        var entregas = new List<JsonElement>();
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("AREA7_CALENDARIO_URL", "http://calendario");
            builder.UseSetting("EVENTOS_DESTINOS", "http://receptor/internos/eventos");
            builder.UseSetting("Fundacion:ZonaHoraria", "America/Caracas");
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient(Infrastructure.Calendario.ConsultaDePeriodosHttp.NombreHttpClient)
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(req =>
                        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(new { id = periodoId, codigo = "2026-2" })
                        })));
                services.AddSingleton<IReloj>(new RelojEnMedianoche(caso == "medianocheExacta"));
                services.AddHttpClient<IAutorizacionDeRevocacion, AutorizacionDeRevocacionHttp>(http =>
                    http.BaseAddress = new Uri("http://administracion/"))
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(async req =>
                    {
                        var datos = await req.Content!.ReadFromJsonAsync<JsonElement>();
                        if (caso == "servicioCaido") return new(HttpStatusCode.ServiceUnavailable);
                        Assert.Equal("RevocarBecas", datos.GetProperty("permiso").GetString());
                        Assert.Equal(programa, datos.GetProperty("programaId").GetGuid());
                        Assert.Equal(persona, datos.GetProperty("personaId").GetGuid());
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(new { permitido = caso != "conflicto" })
                        };
                    }));
                services.AddHttpClient<IServicioOtp, Infrastructure.Seguridad.ServicioOtpIdentidad>(http =>
                    http.BaseAddress = new Uri("http://administracion/"))
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(async req =>
                    {
                        consultas++;
                        var datos = await req.Content!.ReadFromJsonAsync<JsonElement>();
                        var h = datos.GetProperty("huella").GetString();
                        if (req.RequestUri!.AbsolutePath.EndsWith("/emitir"))
                        {
                            if (caso == "sinCorreo")
                                return new(HttpStatusCode.UnprocessableEntity) { Content = JsonContent.Create(new { codigo = "Otp.SinCorreo" }) };
                            huella = h;
                            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { venceEn = DateTimeOffset.UtcNow }) };
                        }
                        Assert.Equal(huella, h);
                        return caso == "invalido"
                            ? new(HttpStatusCode.UnprocessableEntity) { Content = JsonContent.Create(new { codigo = "Otp.Incorrecto", intentosRestantes = 1 }) }
                            : new(HttpStatusCode.OK) { Content = JsonContent.Create(new { validadoEn = DateTimeOffset.UtcNow }) };
                    }));
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClient)
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(async req =>
                    {
                        entregas.Add(await req.Content!.ReadFromJsonAsync<JsonElement>());
                        return new HttpResponseMessage(HttpStatusCode.Accepted);
                    }));
            });
        });
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EmitirJwt("Integracion"));
        var oferta = new
        {
            eventoId = Guid.NewGuid(), tipo = "OfertaAceptada", origen = "Ascenso.Programas",
            contenido = new
            {
                becaId = beca, ofertaId = Guid.NewGuid(), programaId = programa, personaId = persona,
                postulanteId = postulante, becarioId = Guid.NewGuid(), universidadId = Guid.NewGuid(),
                periodoAcademicoId = periodoId, periodo = "2026-2", montoPorPeriodo = 600m,
                duracionEnPeriodos = 2, exigeCompromiso = caso == "otorgada"
            }
        };
        (await client.PostAsJsonAsync("/internos/eventos", oferta)).StatusCode.Should().Be(HttpStatusCode.OK);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        if (caso == "fallaBitacora")
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE bitacora ADD CHECK (tipo_de_evento <> 'BecaRevocada')");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            EmitirJwt("Coordinador", sujeto: actor, otp: caso != "sinOtp"));
        var url = $"/api/seguimiento/becas/{beca}/revocar";
        var solicitud = new { causa = "Otra", motivo = "Motivo" };
        if (caso == "sinToken") client.DefaultRequestHeaders.Authorization = null;
        var emision = await client.PostAsJsonAsync(url + "/otp", solicitud);
        if (caso == "sinCorreo")
        {
            Assert.Equal(422, (int)emision.StatusCode);
            return;
        }
        if (esperado is 403 or 401 or 503)
        {
            Assert.Equal(esperado, (int)emision.StatusCode);
            Assert.Equal(0, consultas);
            return;
        }
        Assert.Equal(200, (int)emision.StatusCode);
        if (caso == "limite")
        {
            for (var i = 0; i < 5; i++) emision = await client.PostAsJsonAsync(url + "/otp", solicitud);
            Assert.Equal(429, (int)emision.StatusCode);
            return;
        }
        Task<HttpResponseMessage> Confirmar() => client.PostAsJsonAsync(url,
            new { solicitud.causa, solicitud.motivo, codigoOtp = "123456" });
        if (caso == "concurrente")
        {
            var respuestas = await Task.WhenAll(Confirmar(), Confirmar());
            Assert.Single(respuestas.Where(r => r.IsSuccessStatusCode));
            Assert.Contains(respuestas, r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest);
        }
        else
        {
            var intentos = caso == "invalido" ? 3 : 1;
            for (var i = 0; i < intentos; i++)
                Assert.Equal(esperado, (int)(await Confirmar()).StatusCode);
        }
        var fila = await db.Becas.AsNoTracking().SingleAsync();
        Assert.Equal(esperado == 200 ? "Revocada" : "Activa", fila.Estado);
        Assert.Equal(esperado == 200 ? 1 : 0, await db.Bitacora.CountAsync(b => b.TipoDeEvento == "BecaRevocada"));
        Assert.Equal(esperado == 200 ? 1 : 0, await db.OutboxMensajes.CountAsync(b => b.Tipo == "BecaRevocada"));
        if (esperado != 200) return;
        await scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
        var contenido = entregas.Single(e => e.GetProperty("tipo").GetString() == "BecaRevocada").GetProperty("contenido");
        Assert.Equal(caso == "otorgada" ? 1 : 2, contenido.GetProperty("versionFinancieraAnterior").GetInt64());
        Assert.False(contenido.TryGetProperty("codigoOtp", out _));
    }
}
